using Glazion.Api.Common;
using Glazion.Application.Common;
using Glazion.Application.Features.Admin.Recipes.Commands.CreateRecipe;
using Glazion.Application.Features.Admin.Recipes.DTOs;
using Glazion.Application.Features.Admin.Recipes.Queries.GetRecipes;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Glazion.Api.Controllers.V2.Admin;

[Route("api/v2/admin/recipes")]
[Authorize(Roles = "Admin")]
public sealed class AdminRecipesController(IMediator mediator) : ApiControllerBase
{
    public sealed record CreateRecipeRequest(string Name, string? Description, string RecipeJson);

    [HttpGet]
    public async Task<ActionResult<PagedResult<RecipeDto>>> List(
        [FromQuery] string? cursor,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(new GetRecipesQuery(cursor, pageSize), cancellationToken);
        return Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<RecipeDto>> Create(
        [FromBody] CreateRecipeRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateRecipeCommand(request.Name, request.Description, request.RecipeJson, CurrentUserId);
        var result = await mediator.Send(command, cancellationToken);
        if (result.IsFailure) return ToActionResult(result);
        return CreatedAtAction(nameof(List), result.Value);
    }
}
