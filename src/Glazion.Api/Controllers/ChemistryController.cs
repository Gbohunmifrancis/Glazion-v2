using Glazion.Api.Chemistry;
using Glazion.Api.Contracts;
using Glazion.Api.Data;
using Glazion.Api.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Api.Controllers;

/// <summary>UMF calculator and materials (PRD §10 "Recipes/UMF"). The apps call this instead of computing UMF locally.</summary>
[ApiController]
[Route("api/v2")]
[Authorize]
public sealed class ChemistryController(UmfCalculationService umf, GlazionDbContext db) : ControllerBase
{
    /// <summary>Stateless calculation; same rows in, same chem out as the client's calculateRecipe. Nothing is stored.</summary>
    [HttpPost("umf/calculate")]
    public ActionResult<UmfCalculateResponse> Calculate(UmfCalculateRequest request)
    {
        try { return Ok(umf.Calculate(request)); }
        catch (ApiProblemException ex) { return ApiProblems.ToResult(HttpContext, ex); }
    }

    [HttpGet("umf/limits")]
    public ActionResult<IReadOnlyList<GlazeLimit>> Limits([FromQuery] string? cone)
    {
        try { return Ok(GlazeChemistry.LimitsForCone(umf.RequireData(), cone)); }
        catch (ApiProblemException ex) { return ApiProblems.ToResult(HttpContext, ex); }
    }

    [HttpGet("materials")]
    public ActionResult<MaterialListResponse> Materials([FromQuery] string? q, [FromQuery] int limit = 50, [FromQuery] int offset = 0)
    {
        try { return Ok(umf.ListMaterials(q, limit, offset)); }
        catch (ApiProblemException ex) { return ApiProblems.ToResult(HttpContext, ex); }
    }

    /// <summary>Calculate a stored recipe and keep the snapshot (UMF-01 "save"). 201 for a new snapshot, 200 when the same inputs were already calculated.</summary>
    [HttpPost("recipes/{recipeId:guid}/calculate")]
    public async Task<ActionResult<RecipeCalculationResponse>> CalculateRecipe(Guid recipeId, CancellationToken cancellationToken)
    {
        var recipe = await db.Recipes.SingleOrDefaultAsync(x => x.Id == recipeId && x.IsActive, cancellationToken);
        return await CalculateAsync(recipe, cancellationToken);
    }

    [HttpPost("recipes/by-code/{code}/calculate")]
    public async Task<ActionResult<RecipeCalculationResponse>> CalculateRecipeByCode(string code, CancellationToken cancellationToken)
    {
        var normalized = LabCode.NormalizeRecipe(code);
        var recipe = normalized is null ? null : await db.Recipes.SingleOrDefaultAsync(x => x.Code == normalized && x.IsActive, cancellationToken);
        return await CalculateAsync(recipe, cancellationToken);
    }

    private async Task<ActionResult<RecipeCalculationResponse>> CalculateAsync(Domain.Recipe? recipe, CancellationToken cancellationToken)
    {
        try
        {
            if (recipe is null) throw new ApiProblemException(404, "recipe_not_found", "Recipe not found", "The recipe does not exist.");
            var result = await umf.CalculateRecipeAsync(recipe, User.GetUserId(), User.IsAdmin(), cancellationToken);
            return result.Created ? StatusCode(201, result) : Ok(result);
        }
        catch (ApiProblemException ex) { return ApiProblems.ToResult(HttpContext, ex); }
    }
}
