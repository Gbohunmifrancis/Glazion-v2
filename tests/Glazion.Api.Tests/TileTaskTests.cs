using Glazion.Api.Contracts;
using Glazion.Api.Data;
using Glazion.Api.Domain;
using Glazion.Api.Chemistry;
using Glazion.Api.Infrastructure;
using Glazion.Api.Retrieval;
using Glazion.Api.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Glazion.Api.Tests;

/// <summary>The tile task fixture, shared with the submission tests.</summary>
public sealed class TileTaskTests_Fixture : IAsyncDisposable
{
    private readonly TileTaskTests.Fixture _inner = new();
    public GlazionDbContext Db => _inner.Db;
    public AppUser Admin => _inner.Admin;
    public AppUser Ada => _inner.Ada;
    public AppUser Ben => _inner.Ben;
    public Recipe Celadon => _inner.Celadon;
    public Recipe Shino => _inner.Shino;
    public TileTaskService Tasks => _inner.Tasks;
    public async Task<TileTaskTests_Fixture> InitAsync() { await _inner.InitAsync(); return this; }
    public Task ReadyForPhotoAsync(AppUser owner, params Guid[] ids) => _inner.ReadyForPhotoAsync(owner, ids);
    public Task<Upload> PhotoAsync(Guid taskId, AppUser owner, UploadStatus status) => _inner.PhotoAsync(taskId, owner, status);
    public Task<TileTaskDto> GetAsync(Guid id) => _inner.GetAsync(id);
    public ValueTask DisposeAsync() => _inner.DisposeAsync();
}

public sealed class TileTaskTests
{
    internal sealed class Fixture : IAsyncDisposable
    {
        public GlazionDbContext Db { get; } = new(new DbContextOptionsBuilder<GlazionDbContext>().UseInMemoryDatabase("tasks-" + Guid.NewGuid()).Options);
        public AppUser Admin { get; } = new() { Id = Guid.NewGuid(), Username = "admin", Role = UserRole.Admin, Status = AccountStatus.Active };
        public AppUser Ada { get; } = new() { Id = Guid.NewGuid(), Username = "ada", Role = UserRole.User, Status = AccountStatus.Active, ParticipantCode = "A01" };
        public AppUser Ben { get; } = new() { Id = Guid.NewGuid(), Username = "ben", Role = UserRole.User, Status = AccountStatus.Active, ParticipantCode = "A02" };
        public AppUser Pending { get; } = new() { Id = Guid.NewGuid(), Username = "new", Role = UserRole.User, Status = AccountStatus.Pending };
        public Recipe Celadon { get; } = new() { Id = Guid.NewGuid(), Name = "Celadon", Code = "A01-B1-001" };
        public Recipe Shino { get; } = new() { Id = Guid.NewGuid(), Name = "Shino" };
        public TileTaskService Tasks { get; }

        public Fixture() => Tasks = new TileTaskService(Db, Options.Create(new IngestionOptions()), NullLogger<TileTaskService>.Instance);

        public async Task<Fixture> InitAsync()
        {
            Db.Users.AddRange(Admin, Ada, Ben, Pending);
            Db.Recipes.AddRange(Celadon, Shino);
            await Db.SaveChangesAsync();
            return this;
        }

        public Task<AssignTileTasksResponse> AssignAsync(AppUser to, IReadOnlyCollection<Guid> recipes, IReadOnlyCollection<string>? bodies = null, DateOnly? dueOn = null) =>
            Tasks.AssignAsync(new AssignTileTasksRequest(recipes, bodies, to.Id, dueOn, "Two coats, dipped"), Admin.Id, CancellationToken.None);

        /// <summary>A photo sent for the task by its owner, at a given status (what the capture flow and review leave behind).</summary>
        public async Task<Upload> PhotoAsync(Guid taskId, AppUser owner, UploadStatus status, string? reviewNote = null)
        {
            var task = await Db.TileTasks.AsNoTracking().SingleAsync(t => t.Id == taskId);
            var upload = new Upload
            {
                Id = Guid.CreateVersion7(), OwnerUserId = owner.Id, CaptureCodeId = Guid.NewGuid(), RecipeId = task.RecipeId, ClayBody = task.ClayBody, TileTaskId = taskId,
                ObjectKey = $"k/{Guid.NewGuid()}", OriginalFileName = "tile.jpg", ContentType = "image/jpeg", Status = status, ReviewNote = reviewNote,
                CreatedAt = DateTimeOffset.UtcNow
            };
            Db.Uploads.Add(upload);
            await Db.SaveChangesAsync();
            Db.ChangeTracker.Clear();
            return upload;
        }

        public Task<TileTaskDto> GetAsync(Guid taskId) => Tasks.GetAsync(taskId, null, true, CancellationToken.None);

        /// <summary>The participant marks the tiles made and submits them; the admin approves: ready to photograph.</summary>
        public async Task ReadyForPhotoAsync(AppUser owner, params Guid[] taskIds)
        {
            foreach (var id in taskIds) await Tasks.MarkDoneAsync(owner.Id, id, CancellationToken.None);
            await Tasks.SubmitAsync(owner.Id, taskIds, CancellationToken.None);
            await Tasks.ApproveSubmissionsAsync(taskIds, Admin.Id, CancellationToken.None);
            Db.ChangeTracker.Clear();
        }

        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    [Fact]
    public async Task Assigning_makes_one_task_per_clay_body_and_assigning_again_creates_nothing()
    {
        await using var f = await new Fixture().InitAsync();

        var first = await f.AssignAsync(f.Ada, [f.Celadon.Id, f.Shino.Id], dueOn: TileTaskService.Today.AddDays(3));
        var again = await f.AssignAsync(f.Ben, [f.Celadon.Id], ["porcelain"]);

        Assert.Equal(6, first.Created.Count); // 2 recipes x 3 clay bodies, in the order assigned
        Assert.Equal(["porcelain", "stoneware", "red_body"], first.Created.Where(t => t.RecipeId == f.Celadon.Id).Select(t => t.ClayBody));
        Assert.All(first.Created, t => Assert.Equal((TileTaskStage.Assigned, "ada", "Two coats, dipped"), (t.Stage, t.AssignedUsername, t.Note)));
        Assert.False(first.ParticipantCanUpload); // no capture code yet
        Assert.Empty(again.Created);
        var skipped = Assert.Single(again.Skipped);
        Assert.Equal(("porcelain", "ada"), (skipped.ClayBody, skipped.AssignedUsername));
        var history = Assert.Single((await f.GetAsync(first.Created[0].Id)).History!);
        Assert.Equal((TileTaskEventKind.Assigned, "admin", "ada"), (history.Kind, history.ActorUsername, history.ToUsername));
    }

    [Fact]
    public async Task Only_active_participants_take_tasks_and_due_dates_cannot_be_in_the_past()
    {
        await using var f = await new Fixture().InitAsync();

        var admin = await Assert.ThrowsAsync<ApiProblemException>(() => f.AssignAsync(f.Admin, [f.Celadon.Id]));
        var pending = await Assert.ThrowsAsync<ApiProblemException>(() => f.AssignAsync(f.Pending, [f.Celadon.Id]));
        var past = await Assert.ThrowsAsync<ApiProblemException>(() => f.AssignAsync(f.Ada, [f.Celadon.Id], dueOn: TileTaskService.Today.AddDays(-1)));
        var body = await Assert.ThrowsAsync<ApiProblemException>(() => f.AssignAsync(f.Ada, [f.Celadon.Id], ["earthenware"]));

        Assert.All(new[] { admin, pending, past, body }, ex => Assert.Equal(400, ex.Status));
        Assert.Empty(f.Db.TileTasks);
    }

    [Fact]
    public async Task A_task_moves_from_made_to_submitted_to_approved_to_its_photo_and_back_to_waiting_for_one_when_the_photo_is_rejected()
    {
        await using var f = await new Fixture().InitAsync();
        var task = (await f.AssignAsync(f.Ada, [f.Celadon.Id], ["stoneware"])).Created[0];

        var done = await f.Tasks.MarkDoneAsync(f.Ada.Id, task.Id, CancellationToken.None);
        var submitted = Assert.Single((await f.Tasks.SubmitAsync(f.Ada.Id, null, CancellationToken.None)).Submitted);
        var ready = Assert.Single((await f.Tasks.ApproveSubmissionsAsync([task.Id], f.Admin.Id, CancellationToken.None)).Updated);
        f.Db.ChangeTracker.Clear();
        var rejected = await f.PhotoAsync(task.Id, f.Ada, UploadStatus.NeedsReview);
        var inReview = await f.GetAsync(task.Id);
        rejected.Status = UploadStatus.Rejected; rejected.ReviewNote = "Out of focus";
        f.Db.Uploads.Update(rejected); await f.Db.SaveChangesAsync(); f.Db.ChangeTracker.Clear();
        var retake = await f.GetAsync(task.Id);
        await f.PhotoAsync(task.Id, f.Ada, UploadStatus.Indexed);
        var approved = await f.GetAsync(task.Id);

        Assert.Equal(TileTaskStage.Done, done.Stage);
        Assert.Equal((TileTaskStage.Submitted, true), (submitted.Stage, submitted.SubmittedAt is not null));
        Assert.Equal((TileTaskStage.AwaitingCapture, true), (ready.Stage, ready.SubmissionApprovedAt is not null));
        Assert.Equal(TileTaskStage.InReview, inReview.Stage);
        Assert.Equal((TileTaskStage.AwaitingCapture, "Out of focus"), (retake.Stage, retake.RetakeReason)); // take the photo again
        Assert.Equal((TileTaskStage.Approved, (string?)null), (approved.Stage, approved.RetakeReason));
        Assert.Equal([TileTaskEventKind.Assigned, TileTaskEventKind.MarkedDone, TileTaskEventKind.Submitted, TileTaskEventKind.SubmissionApproved],
            approved.History!.Select(e => e.Kind));
        var summary = await f.Tasks.SummaryAsync(f.Db.TileTasks, CancellationToken.None);
        Assert.Equal(new TileTaskSummaryDto(0, 0, 0, 1, 0, 0, 0, 0), summary);
    }

    [Fact]
    public async Task Reassigning_moves_an_open_task_to_a_fresh_start_and_keeps_its_history()
    {
        await using var f = await new Fixture().InitAsync();
        var task = (await f.AssignAsync(f.Ada, [f.Celadon.Id], ["porcelain"])).Created[0];
        await f.Tasks.MarkDoneAsync(f.Ada.Id, task.Id, CancellationToken.None);

        var moved = (await f.Tasks.ReassignAsync([task.Id], f.Ben.Id, TileTaskService.Today.AddDays(2), "Ada did not come in", null, true, f.Admin.Id, CancellationToken.None)).Reassigned[0];
        var detail = await f.GetAsync(task.Id);

        // Ben starts from "to make": Ada's done belongs to her assignment
        Assert.Equal((TileTaskStage.Assigned, "ben", (DateTimeOffset?)null, (Guid?)null), (moved.Stage, moved.AssignedUsername, moved.DoneAt, moved.PhotoUploadId));
        Assert.Equal(TileTaskService.Today.AddDays(2), moved.DueOn);
        Assert.Equal([TileTaskEventKind.Assigned, TileTaskEventKind.MarkedDone, TileTaskEventKind.Reassigned], detail.History!.Select(e => e.Kind));
        var reassigned = detail.History![2];
        Assert.Equal(("ada", "ben", "Ada did not come in"), (reassigned.FromUsername, reassigned.ToUsername, reassigned.Note));
        // Ada no longer sees it; Ben does
        await Assert.ThrowsAsync<ApiProblemException>(() => f.Tasks.MarkDoneAsync(f.Ada.Id, task.Id, CancellationToken.None));
        Assert.Equal(TileTaskStage.Done, (await f.Tasks.MarkDoneAsync(f.Ben.Id, task.Id, CancellationToken.None)).Stage);
    }

    [Fact]
    public async Task A_task_whose_photo_is_in_review_cannot_be_moved_or_cancelled_and_bulk_moves_say_why()
    {
        await using var f = await new Fixture().InitAsync();
        var created = (await f.AssignAsync(f.Ada, [f.Celadon.Id], ["porcelain", "stoneware"])).Created;
        await f.PhotoAsync(created[0].Id, f.Ada, UploadStatus.NeedsReview);

        var single = await Assert.ThrowsAsync<ApiProblemException>(() => f.Tasks.ReassignAsync([created[0].Id], f.Ben.Id, null, null, null, true, f.Admin.Id, CancellationToken.None));
        var cancel = await Assert.ThrowsAsync<ApiProblemException>(() => f.Tasks.CancelAsync(created[0].Id, new CancelTileTaskRequest(null, null), f.Admin.Id, CancellationToken.None));
        var bulk = await f.Tasks.ReassignAsync([created[0].Id, created[1].Id, Guid.NewGuid()], f.Ben.Id, null, null, null, false, f.Admin.Id, CancellationToken.None);

        Assert.Equal((409, "task_in_review"), (single.Status, single.Code));
        Assert.Equal((409, "task_in_review"), (cancel.Status, cancel.Code));
        Assert.Equal(created[1].Id, Assert.Single(bulk.Reassigned).Id);
        Assert.Equal(["in_review", "not_found"], bulk.Skipped.Select(s => s.Reason));
    }

    [Fact]
    public async Task A_stale_version_is_refused_and_a_cancelled_tile_can_be_assigned_again()
    {
        await using var f = await new Fixture().InitAsync();
        var task = (await f.AssignAsync(f.Ada, [f.Shino.Id], ["red_body"])).Created[0];
        await f.Tasks.UpdateAsync(task.Id, new UpdateTileTaskRequest(TileTaskService.Today.AddDays(5), null, null, task.Version), f.Admin.Id, CancellationToken.None);

        var stale = await Assert.ThrowsAsync<ApiProblemException>(() => f.Tasks.CancelAsync(task.Id, new CancelTileTaskRequest(null, task.Version), f.Admin.Id, CancellationToken.None));
        var cancelled = await f.Tasks.CancelAsync(task.Id, new CancelTileTaskRequest("Recipe withdrawn", null), f.Admin.Id, CancellationToken.None);
        var reassigned = await f.AssignAsync(f.Ben, [f.Shino.Id], ["red_body"]);

        Assert.Equal((409, "task_changed"), (stale.Status, stale.Code));
        Assert.Equal(TileTaskStage.Cancelled, cancelled.Stage);
        Assert.Equal("ben", Assert.Single(reassigned.Created).AssignedUsername);
        await Assert.ThrowsAsync<ApiProblemException>(() => f.Tasks.MarkDoneAsync(f.Ada.Id, task.Id, CancellationToken.None)); // participants never see cancelled tasks
    }

    [Fact]
    public async Task Done_can_be_taken_back_only_until_a_photo_is_sent()
    {
        await using var f = await new Fixture().InitAsync();
        var created = (await f.AssignAsync(f.Ada, [f.Celadon.Id], ["porcelain", "stoneware"])).Created;
        await f.Tasks.MarkDoneAsync(f.Ada.Id, created[0].Id, CancellationToken.None);
        await f.Tasks.MarkDoneAsync(f.Ada.Id, created[1].Id, CancellationToken.None);
        await f.PhotoAsync(created[1].Id, f.Ada, UploadStatus.Uploaded);

        var undone = await f.Tasks.UndoDoneAsync(f.Ada.Id, created[0].Id, CancellationToken.None);
        var refused = await Assert.ThrowsAsync<ApiProblemException>(() => f.Tasks.UndoDoneAsync(f.Ada.Id, created[1].Id, CancellationToken.None));
        var notHers = await Assert.ThrowsAsync<ApiProblemException>(() => f.Tasks.MarkDoneAsync(f.Ben.Id, created[0].Id, CancellationToken.None));

        Assert.Equal(TileTaskStage.Assigned, undone.Stage);
        Assert.Equal((409, "task_photo_sent"), (refused.Status, refused.Code));
        Assert.Equal(404, notHers.Status);
    }

    [Fact]
    public async Task Overdue_means_past_due_with_no_photo_in_review_or_approved()
    {
        await using var f = await new Fixture().InitAsync();
        var created = (await f.AssignAsync(f.Ada, [f.Celadon.Id], dueOn: TileTaskService.Today)).Created;
        foreach (var t in f.Db.TileTasks) t.DueOn = TileTaskService.Today.AddDays(-2); // time passes
        await f.Db.SaveChangesAsync(); f.Db.ChangeTracker.Clear();
        await f.PhotoAsync(created[0].Id, f.Ada, UploadStatus.NeedsReview);

        var overdue = await TileTaskService.WhereOverdue(TileTaskService.Rows(f.Db.TileTasks), TileTaskService.Today).Select(r => r.Task.Id).ToListAsync();
        var dtos = await Task.WhenAll(created.Select(t => f.GetAsync(t.Id)));

        Assert.Equal(created.Skip(1).Select(t => t.Id).Order(), overdue.Order());
        Assert.Equal([false, true, true], dtos.Select(d => d.Overdue));
    }

    [Fact]
    public async Task A_photo_takes_its_task_once_the_tile_is_approved_or_is_refused_when_it_does_not_fit()
    {
        await using var f = await new Fixture().InitAsync();
        var created = (await f.AssignAsync(f.Ada, [f.Celadon.Id], ["porcelain", "stoneware"])).Created;
        Assert.Equal(["porcelain", "stoneware"], created.Select(t => t.ClayBody)); // in the order assigned
        var now = DateTimeOffset.UtcNow;

        // Not before the tile is made, submitted and approved: by its id, or the old way (recipe and clay body).
        var toMake = await Assert.ThrowsAsync<ApiProblemException>(() => f.Tasks.ForUploadAsync(f.Ada.Id, created[0].Id, null, null, now, CancellationToken.None));
        await f.Tasks.MarkDoneAsync(f.Ada.Id, created[1].Id, CancellationToken.None);
        await f.Tasks.SubmitAsync(f.Ada.Id, [created[1].Id], CancellationToken.None);
        f.Db.ChangeTracker.Clear();
        var waiting = await Assert.ThrowsAsync<ApiProblemException>(() => f.Tasks.ForUploadAsync(f.Ada.Id, null, f.Celadon, "stoneware", now, CancellationToken.None));
        Assert.Equal(("task_not_submitted", "task_not_approved"), (toMake.Code, waiting.Code));
        f.Db.ChangeTracker.Clear();
        await f.Tasks.ApproveSubmissionsAsync([created[1].Id], f.Admin.Id, CancellationToken.None);
        await f.ReadyForPhotoAsync(f.Ada, created[0].Id);

        var byId = await f.Tasks.ForUploadAsync(f.Ada.Id, created[0].Id, null, null, now, CancellationToken.None);
        f.Db.ChangeTracker.Clear();
        var byMatch = await f.Tasks.ForUploadAsync(f.Ada.Id, null, f.Celadon, "stoneware", now, CancellationToken.None);
        f.Db.ChangeTracker.Clear();
        var noMatch = await f.Tasks.ForUploadAsync(f.Ada.Id, null, f.Shino, "stoneware", now, CancellationToken.None);
        var notHers = await Assert.ThrowsAsync<ApiProblemException>(() => f.Tasks.ForUploadAsync(f.Ben.Id, created[0].Id, null, null, now, CancellationToken.None));
        var wrongBody = await Assert.ThrowsAsync<ApiProblemException>(() => f.Tasks.ForUploadAsync(f.Ada.Id, created[0].Id, null, "red_body", now, CancellationToken.None));
        await f.PhotoAsync(created[0].Id, f.Ada, UploadStatus.NeedsReview);
        var inReview = await Assert.ThrowsAsync<ApiProblemException>(() => f.Tasks.ForUploadAsync(f.Ada.Id, created[0].Id, null, null, now, CancellationToken.None));

        Assert.Equal((created[0].Id, f.Celadon.Id, "porcelain"), (byId!.Id, byId.Recipe.Id, byId.ClayBody));
        Assert.Equal(created[1].Id, byMatch!.Id);
        Assert.Null(noMatch);
        Assert.Equal(("task_not_found", "task_clay_body_mismatch", "task_in_review"), (notHers.Code, wrongBody.Code, inReview.Code));
    }
}

public sealed class TileSubmissionTests
{
    private static async Task<(TileTaskTests_Fixture F, IReadOnlyList<TileTaskDto> Tasks)> SetUpAsync()
    {
        var f = await new TileTaskTests_Fixture().InitAsync();
        var created = (await f.Tasks.AssignAsync(new AssignTileTasksRequest([f.Celadon.Id, f.Shino.Id], ["porcelain"], f.Ada.Id, null, null), f.Admin.Id, CancellationToken.None)).Created;
        return (f, created);
    }

    [Fact]
    public async Task Made_tiles_are_submitted_as_a_set_and_leave_the_participants_hands()
    {
        var (f, t) = await SetUpAsync();
        await using var _ = f;
        Assert.Equal("nothing_to_submit", (await Assert.ThrowsAsync<ApiProblemException>(() => f.Tasks.SubmitAsync(f.Ada.Id, null, CancellationToken.None))).Code);
        await f.Tasks.MarkDoneAsync(f.Ada.Id, t[0].Id, CancellationToken.None);

        // Listing a tile still to make skips it with why; the made one goes.
        var sent = await f.Tasks.SubmitAsync(f.Ada.Id, [t[0].Id, t[1].Id, Guid.NewGuid()], CancellationToken.None);
        Assert.Equal(t[0].Id, Assert.Single(sent.Submitted).Id);
        Assert.Equal(sent.SubmissionId, sent.Submitted[0].SubmissionId);
        Assert.Equal(["not_done", "not_found"], sent.Skipped.Select(x => x.Reason));
        f.Db.ChangeTracker.Clear();

        // Submitted: no undo, no move, and no longer overdue or open.
        var undo = await Assert.ThrowsAsync<ApiProblemException>(() => f.Tasks.UndoDoneAsync(f.Ada.Id, t[0].Id, CancellationToken.None));
        var move = await f.Tasks.ReassignAsync([t[0].Id, t[1].Id], f.Ben.Id, null, null, null, false, f.Admin.Id, CancellationToken.None);
        Assert.Equal((409, "task_submitted"), (undo.Status, undo.Code));
        Assert.Equal(t[1].Id, Assert.Single(move.Reassigned).Id);
        Assert.Equal("submitted", Assert.Single(move.Skipped).Reason);
        var summary = await f.Tasks.SummaryAsync(f.Db.TileTasks, CancellationToken.None);
        Assert.Equal((1, 0, 1), (summary.Assigned, summary.Done, summary.Submitted));
    }

    [Fact]
    public async Task An_admin_returns_a_submission_with_a_reason_the_participant_sees_until_they_submit_again()
    {
        var (f, t) = await SetUpAsync();
        await using var _ = f;
        foreach (var task in t) await f.Tasks.MarkDoneAsync(f.Ada.Id, task.Id, CancellationToken.None);
        var set = await f.Tasks.SubmitAsync(f.Ada.Id, null, CancellationToken.None);
        Assert.Equal(2, set.Submitted.Count);
        f.Db.ChangeTracker.Clear();

        Assert.Equal("validation_error", (await Assert.ThrowsAsync<ApiProblemException>(() => f.Tasks.ReturnSubmissionsAsync([t[0].Id], " ", f.Admin.Id, CancellationToken.None))).Code);
        var returned = await f.Tasks.ReturnSubmissionsAsync([t[0].Id], "Glaze too thin, dip again", f.Admin.Id, CancellationToken.None);
        var approved = await f.Tasks.ApproveSubmissionsAsync([t[0].Id, t[1].Id], f.Admin.Id, CancellationToken.None);
        f.Db.ChangeTracker.Clear();

        var back = Assert.Single(returned.Updated);
        Assert.Equal((TileTaskStage.Done, "Glaze too thin, dip again", (Guid?)null), (back.Stage, back.ReturnNote, back.SubmissionId));
        Assert.Equal(t[1].Id, Assert.Single(approved.Updated).Id);                    // the other tile of the set
        Assert.Equal("done", Assert.Single(approved.Skipped).Reason);                  // the returned one is not submitted any more
        var history = (await f.GetAsync(t[0].Id)).History!;
        Assert.Equal((TileTaskEventKind.SubmissionReturned, "Glaze too thin, dip again"), (history[^1].Kind, history[^1].Note));

        var again = Assert.Single((await f.Tasks.SubmitAsync(f.Ada.Id, null, CancellationToken.None)).Submitted);
        Assert.Equal((TileTaskStage.Submitted, (string?)null), (again.Stage, again.ReturnNote));
        Assert.NotEqual(set.SubmissionId, again.SubmissionId);                          // a new set
    }

    [Fact]
    public async Task An_approval_can_be_undone_until_the_photo_is_sent()
    {
        var (f, t) = await SetUpAsync();
        await using var _ = f;
        await f.ReadyForPhotoAsync(f.Ada, t[0].Id, t[1].Id);
        await f.PhotoAsync(t[1].Id, f.Ada, UploadStatus.NeedsReview);

        var result = await f.Tasks.ReturnSubmissionsAsync([t[0].Id, t[1].Id], "Wrong clay body", f.Admin.Id, CancellationToken.None);
        Assert.Equal(TileTaskStage.Done, Assert.Single(result.Updated).Stage);
        Assert.Equal("in_review", Assert.Single(result.Skipped).Reason);
    }

    [Fact]
    public async Task The_participants_list_comes_in_working_order_with_each_recipe_as_mixed()
    {
        var (f, t) = await SetUpAsync();
        await using var _ = f;
        var baseGlaze = new BaseGlaze { Id = Guid.NewGuid(), OwnerUserId = f.Ada.Id, ParticipantCode = "A01", BaseNumber = 1, Code = "A01-B1", Name = "Leach",
            FormulationJson = """[{"rawName":"Silica","amount":30,"unit":"%"},{"rawName":"Kaolin","amount":70,"unit":"%"}]""" };
        f.Db.BaseGlazes.Add(baseGlaze);
        var celadon = await f.Db.Recipes.SingleAsync(r => r.Id == f.Celadon.Id);
        celadon.BaseGlazeId = baseGlaze.Id;
        celadon.AdditionsJson = """[{"rawName":"Ochre","amount":2,"unit":"%"}]""";
        celadon.RecipeJson = """{"full":[{"rawName":"Silica","amount":30,"unit":"%"},{"rawName":"Kaolin","amount":70,"unit":"%"},{"rawName":"Ochre","amount":2,"unit":"%"}]}""";
        await f.Db.SaveChangesAsync();
        await f.ReadyForPhotoAsync(f.Ada, t[0].Id);                       // Celadon: ready to photograph; Shino: still to make
        var controller = new Glazion.Api.Controllers.MyTasksController(f.Db, f.Tasks,
            new MatchCheckService(f.Db, null!, new ChemistryDataProvider(TestChemistry.Data())))
        {
            ControllerContext = new Microsoft.AspNetCore.Mvc.ControllerContext
            {
                HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext
                {
                    User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
                        [new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, f.Ada.Id.ToString())], "test"))
                }
            }
        };

        var list = (IReadOnlyList<TileTaskDto>)((Microsoft.AspNetCore.Mvc.ObjectResult)await controller.List(null, null, null, CancellationToken.None)).Value!;

        Assert.Equal([(t[1].Id, TileTaskStage.Assigned), (t[0].Id, TileTaskStage.AwaitingCapture)], list.Select(x => (x.Id, x.Stage)));
        var recipe = list[1].Recipe!;
        Assert.Equal(("A01-B1", "Leach"), (recipe.BaseCode, recipe.BaseName));
        Assert.Equal(["Silica", "Kaolin"], recipe.Base.Select(m => m.Name));
        Assert.Equal(("Ochre", 2m), (Assert.Single(recipe.Additions).Name, recipe.Additions[0].Amount));
        Assert.Equal(3, recipe.Materials.Count);
        Assert.NotNull((await controller.Get(t[1].Id, CancellationToken.None)).Recipe);
    }
}

public sealed class RegisterBaseWithVariationsTests
{
    [Fact]
    public async Task The_register_form_makes_the_base_its_series_and_the_tasks_in_one_step()
    {
        await using var db = new GlazionDbContext(new DbContextOptionsBuilder<GlazionDbContext>().UseInMemoryDatabase("base-flow-" + Guid.NewGuid()).Options);
        var admin = new AppUser { Id = Guid.NewGuid(), Username = "admin", Role = UserRole.Admin, Status = AccountStatus.Active };
        var ada = new AppUser { Id = Guid.NewGuid(), Username = "ada", Role = UserRole.User, Status = AccountStatus.Active, ParticipantCode = "A01" };
        db.Users.AddRange(admin, ada);
        await db.SaveChangesAsync();
        var tasks = new TileTaskService(db, Options.Create(new IngestionOptions()), NullLogger<TileTaskService>.Instance);
        var controller = new Glazion.Api.Controllers.AdminController(db, null!, new LabCodeService(db), null!, NullLogger<Glazion.Api.Controllers.AdminController>.Instance)
        {
            ControllerContext = new Microsoft.AspNetCore.Mvc.ControllerContext
            {
                HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext
                {
                    User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
                        [new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, admin.Id.ToString()), new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Role, "Admin")], "test"))
                }
            }
        };
        static RegisterVariationRequest Iron(decimal pct) => new($"Bamboo + {pct}% Red Iron Oxide", null, [new MaterialRow("Red Iron Oxide", pct, "%")]);
        var bamboo = new RegisterBaseGlazeRequest(null, ada.Id, "Bamboo", null, [new MaterialRow("Silica", 30, "%"), new MaterialRow("EPK", 20, "%"), new MaterialRow("Whiting", 20, "%"), new MaterialRow("Custer Feldspar", 30, "%")], null, null);

        var result = (RegisterBaseWithVariationsResponse)((Microsoft.AspNetCore.Mvc.ObjectResult)(await controller.RegisterBaseWithVariations(
            new RegisterBaseWithVariationsRequest(bamboo, null, [Iron(1), Iron(2), Iron(3)], new AssignVariationsRequest(ada.Id, ["porcelain"], new DateOnly(2026, 11, 2), "Dip, two coats")),
            tasks, CancellationToken.None)).Result!).Value!;

        Assert.Equal("A01-B1", result.Base.Code);
        Assert.Equal(["A01-B1-001", "A01-B1-002", "A01-B1-003"], result.Variations.Select(v => v.Code));
        Assert.Equal(3, result.Assigned!.Created.Count);
        Assert.All(result.Assigned.Created, t => Assert.Equal(("porcelain", ada.Id, new DateOnly(2026, 11, 2)), (t.ClayBody, t.AssignedUserId, t.DueOn)));

        // A second series on the same base, without assigning: numbered on from the first.
        var more = (RegisterBaseWithVariationsResponse)((Microsoft.AspNetCore.Mvc.ObjectResult)(await controller.RegisterBaseWithVariations(
            new RegisterBaseWithVariationsRequest(null, "a01-b1", [Iron(4)], null), tasks, CancellationToken.None)).Result!).Value!;
        Assert.Equal("A01-B1-004", Assert.Single(more.Variations).Code);
        Assert.Null(more.Assigned);

        // The Recipes page: "bamboo" finds the base's variations, each with who has it and how far it has got.
        Task<PagedResult<RecipeDto>> List(string? search = null, Guid? user = null, bool? assigned = null, TileTaskStage? stage = null) =>
            controller.Recipes(null, null, null, search, null, user, assigned, stage, null, tasks, CancellationToken.None);
        var bambooRecipes = await List("bamboo");
        Assert.Equal(["A01-B1-004", "A01-B1-003", "A01-B1-002", "A01-B1-001"], bambooRecipes.Items.Select(r => r.Code));
        Assert.All(bambooRecipes.Items, r => Assert.Equal("Bamboo", r.BaseName));
        var first = bambooRecipes.Items.Single(r => r.Code == "A01-B1-001");
        Assert.Equal(("ada", TileTaskStage.Assigned, "porcelain"), (first.Tasks![0].AssignedUsername, first.Tasks[0].Stage, first.Tasks[0].ClayBody));
        Assert.Empty(bambooRecipes.Items.Single(r => r.Code == "A01-B1-004").Tasks!);
        Assert.Equal(["A01-B1-004"], (await List(assigned: false)).Items.Select(r => r.Code));
        Assert.Equal(3, (await List(user: ada.Id)).Items.Count);
        Assert.Equal(3, (await List(stage: TileTaskStage.Assigned)).Items.Count);
        Assert.Empty((await List(stage: TileTaskStage.Approved)).Items);

        // Either a new base or an existing one, and nothing to assign without variations.
        await Assert.ThrowsAsync<ApiProblemException>(() => controller.RegisterBaseWithVariations(new RegisterBaseWithVariationsRequest(bamboo, "A01-B1", null, null), tasks, CancellationToken.None));
        await Assert.ThrowsAsync<ApiProblemException>(() => controller.RegisterBaseWithVariations(new RegisterBaseWithVariationsRequest(null, "A01-B1", [], new AssignVariationsRequest(ada.Id, null, null, null)), tasks, CancellationToken.None));
    }
}
