using Glazion.Api.Common;
using Glazion.Application.Common;
using Glazion.Application.Features.Admin.CaptureCodes.Commands.AssignRecipesToCode;
using Glazion.Application.Features.Admin.CaptureCodes.Commands.CreateCaptureCode;
using Glazion.Application.Features.Admin.CaptureCodes.Commands.RemoveRecipeFromCode;
using Glazion.Application.Features.Admin.CaptureCodes.Commands.RevokeCaptureCode;
using Glazion.Application.Features.Admin.CaptureCodes.DTOs;
using Glazion.Application.Features.Admin.CaptureCodes.Queries.GetCaptureCodeRecipes;
using Glazion.Application.Features.Admin.CaptureCodes.Queries.GetCaptureCodes;
using Glazion.Application.Features.Admin.Recipes.DTOs;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Glazion.Api.Controllers.V2.Admin;

[Route("api/v2/admin/capture-codes")]
[Authorize(Roles = "Admin")]
public sealed class AdminCaptureCodesController(IMediator mediator) : ApiControllerBase
{
    public sealed record CreateCodeRequest(
        Guid AssignedUserId,
        string? LabelPrefix,
        Guid? InstructionVersionId,
        Guid? DefaultTileVariantId,
        DateTimeOffset? ExpiresAt);

    public sealed record AssignRecipesRequest(IReadOnlyCollection<Guid> RecipeIds);

    [HttpGet]
    public async Task<ActionResult<PagedResult<CaptureCodeDto>>> List(
        [FromQuery] Guid? assignedUserId,
        [FromQuery] bool? activeOnly,
        [FromQuery] string? cursor,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(
            new GetCaptureCodesQuery(assignedUserId, activeOnly, cursor, pageSize),
            cancellationToken);
        return Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<CaptureCodeDto>> Create(
        [FromBody] CreateCodeRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateCaptureCodeCommand(
            request.AssignedUserId,
            request.LabelPrefix,
            request.InstructionVersionId,
            request.DefaultTileVariantId,
            request.ExpiresAt,
            CurrentUserId);
        var result = await mediator.Send(command, cancellationToken);
        if (result.IsFailure) return ToActionResult(result);
        return Created($"/api/v2/admin/capture-codes", result.Value);
    }

    [HttpPost("{codeId:guid}/revoke")]
    public async Task<IActionResult> Revoke(Guid codeId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new RevokeCaptureCodeCommand(codeId, CurrentUserId), cancellationToken);
        return ToResult(result);
    }

    [HttpGet("{codeId:guid}/recipes")]
    public async Task<ActionResult<IReadOnlyList<RecipeDto>>> GetRecipes(Guid codeId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetCaptureCodeRecipesQuery(codeId), cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Adds recipes to the code; recipes already assigned are left as they are.</summary>
    [HttpPost("{codeId:guid}/recipes")]
    public async Task<IActionResult> AssignRecipes(
        Guid codeId,
        [FromBody] AssignRecipesRequest request,
        CancellationToken cancellationToken)
    {
        var command = new AssignRecipesToCodeCommand(codeId, request.RecipeIds, CurrentUserId);
        var result = await mediator.Send(command, cancellationToken);
        return ToResult(result);
    }

    [HttpDelete("{codeId:guid}/recipes/{recipeId:guid}")]
    public async Task<IActionResult> RemoveRecipe(Guid codeId, Guid recipeId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new RemoveRecipeFromCodeCommand(codeId, recipeId, CurrentUserId), cancellationToken);
        return ToResult(result);
    }
}
