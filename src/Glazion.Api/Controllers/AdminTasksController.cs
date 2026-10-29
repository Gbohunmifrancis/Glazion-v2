using Glazion.Api.Contracts;
using Glazion.Api.Data;
using Glazion.Api.Domain;
using Glazion.Api.Infrastructure;
using Glazion.Api.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Glazion.Api.Controllers;

/// <summary>Tile tasks: who is making which recipe on which clay body, by when, and how far it has got (docs/tile-tasks.md).</summary>
[ApiController]
[Route("api/v2/admin/tasks")]
[Authorize(Roles = "Admin")]
public sealed class AdminTasksController(GlazionDbContext db, TileTaskService tasks, IOptions<IngestionOptions> ingestion) : ControllerBase
{
    /// <summary>
    /// Tasks, soonest due first. stage: Assigned, Done, Submitted, AwaitingCapture, InReview, Approved, Cancelled (all but
    /// Cancelled when omitted). overdue=true: past their due date and still to make or not yet submitted. q matches the recipe's code or name and the
    /// participant's username.
    /// </summary>
    [HttpGet]
    public async Task<PagedResult<TileTaskDto>> List([FromQuery] TileTaskStage? stage, [FromQuery] Guid? userId, [FromQuery] Guid? recipeId,
        [FromQuery] string? clayBody, [FromQuery] bool? overdue, [FromQuery] string? q, [FromQuery] string? cursor, [FromQuery] int? pageSize,
        CancellationToken cancellationToken)
    {
        var scope = Scope(userId, recipeId, clayBody, q);
        var rows = TileTaskService.Rows(scope);
        rows = stage is { } s ? TileTaskService.WhereStage(rows, s) : rows.Where(r => r.Task.CancelledAt == null);
        if (overdue == true) rows = TileTaskService.WhereOverdue(rows, TileTaskService.Today);
        return await Paging.PageAsync(TileTaskService.Ordered(rows), cursor, pageSize, page => tasks.MapAsync(page, false, cancellationToken), cancellationToken);
    }

    /// <summary>How many tasks are at each stage, for the same filters as the list (without stage and overdue).</summary>
    [HttpGet("summary")]
    public Task<TileTaskSummaryDto> Summary([FromQuery] Guid? userId, [FromQuery] Guid? recipeId, [FromQuery] string? clayBody, [FromQuery] string? q,
        CancellationToken cancellationToken) =>
        tasks.SummaryAsync(Scope(userId, recipeId, clayBody, q), cancellationToken);

    /// <summary>One task with its history.</summary>
    [HttpGet("{taskId:guid}")]
    public Task<TileTaskDto> Get(Guid taskId, CancellationToken cancellationToken) => tasks.GetAsync(taskId, null, true, cancellationToken);

    /// <summary>
    /// Gives a participant recipes to make: one task per recipe and clay body. Tiles that already have a live task are
    /// skipped and listed, so sending the same request twice creates nothing new.
    /// </summary>
    [HttpPost]
    public Task<AssignTileTasksResponse> Assign(AssignTileTasksRequest request, CancellationToken cancellationToken) =>
        tasks.AssignAsync(request, User.GetUserId(), cancellationToken);

    /// <summary>Changes the due date or the note. Refused once the task is cancelled.</summary>
    [HttpPatch("{taskId:guid}")]
    public Task<TileTaskDto> Update(Guid taskId, UpdateTileTaskRequest request, CancellationToken cancellationToken) =>
        tasks.UpdateAsync(taskId, request, User.GetUserId(), cancellationToken);

    /// <summary>
    /// Moves the task to another participant, e.g. when the first did not come in. Only while it is to make, or made and
    /// not yet submitted. The new participant starts from "to make"; the recipe's code stays the same.
    /// </summary>
    [HttpPost("{taskId:guid}/reassign")]
    public async Task<TileTaskDto> Reassign(Guid taskId, ReassignTileTaskRequest request, CancellationToken cancellationToken)
    {
        var result = await tasks.ReassignAsync([taskId], request.AssignedUserId, request.DueOn, request.Reason, request.Version, single: true, User.GetUserId(), cancellationToken);
        return result.Reassigned[0];
    }

    /// <summary>Moves several tasks at once (all of one participant's open tasks, say). Tasks that cannot move are listed with why.</summary>
    [HttpPost("reassign")]
    public Task<ReassignTileTasksResponse> ReassignMany(ReassignTileTasksRequest request, CancellationToken cancellationToken) =>
        tasks.ReassignAsync(request.TaskIds ?? [], request.AssignedUserId, request.DueOn, request.Reason, null, single: false, User.GetUserId(), cancellationToken);

    /// <summary>
    /// Approves submitted tiles (stage=Submitted lists them; submissionId groups a set). Each then waits for its photo
    /// once fired. Tiles that are not submitted are listed as skipped, with why.
    /// </summary>
    [HttpPost("approve")]
    public Task<TileTaskBatchResponse> Approve(ApproveTileTasksRequest request, CancellationToken cancellationToken) =>
        tasks.ApproveSubmissionsAsync(request.TaskIds, User.GetUserId(), cancellationToken);

    /// <summary>
    /// Sends submitted tiles back to their participant with a reason (required), made but not submitted, to fix and submit
    /// again. Also undoes an approval while no photo has been sent.
    /// </summary>
    [HttpPost("return")]
    public Task<TileTaskBatchResponse> Return(ReturnTileTasksRequest request, CancellationToken cancellationToken) =>
        tasks.ReturnSubmissionsAsync(request.TaskIds, request.Reason, User.GetUserId(), cancellationToken);

    /// <summary>Withdraws the task. Only while no photo of it is in review or approved; the tile can then be assigned again.</summary>
    [HttpPost("{taskId:guid}/cancel")]
    public Task<TileTaskDto> Cancel(Guid taskId, CancelTileTaskRequest? request, CancellationToken cancellationToken) =>
        tasks.CancelAsync(taskId, request ?? new CancelTileTaskRequest(null, null), User.GetUserId(), cancellationToken);

    private IQueryable<TileTask> Scope(Guid? userId, Guid? recipeId, string? clayBody, string? q)
    {
        var scope = db.TileTasks.AsNoTracking();
        if (userId is { } u) scope = scope.Where(t => t.AssignedUserId == u);
        if (recipeId is { } r) scope = scope.Where(t => t.RecipeId == r);
        if (!string.IsNullOrWhiteSpace(clayBody))
        {
            if (!ingestion.Value.TryNormalizeClayBody(clayBody, out var body) || body is null)
                throw ApiProblems.Validation("clayBody", $"clayBody must be one of {string.Join(", ", ingestion.Value.AllowedClayBodies)}.");
            scope = scope.Where(t => t.ClayBody == body);
        }
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLowerInvariant();
            scope = scope.Where(t => t.Recipe.Name.ToLower().Contains(term) || (t.Recipe.Code != null && t.Recipe.Code.ToLower().Contains(term))
                                     || t.AssignedUser.Username.ToLower().Contains(term));
        }
        return scope;
    }
}
