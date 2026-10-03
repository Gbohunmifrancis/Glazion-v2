using Glazion.Api.Retrieval;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Glazion.Api.Controllers;

/// <summary>
/// Recipe-to-image retrieval (PRD §10 "Retrieval"; plan §10). New routes use the /api/v2 prefix and RFC 7807 problem
/// details with a stable machine-readable "code", as the specification requires for phase-two endpoints.
/// </summary>
[ApiController]
[Route("api/v2/recipe-image")]
[Authorize]
public sealed class RecipeImageController(RecipeImageSearchService search, IOptions<FeatureOptions> features) : ControllerBase
{
    [HttpPost("search")]
    public async Task<ActionResult<RecipeImageSearchResponse>> Search(RecipeImageSearchRequest request, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken cancellationToken)
    {
        if (Disabled()) return FeatureDisabled();
        try { return Ok(await search.SearchAsync(request, Requester(), idempotencyKey, cancellationToken)); }
        catch (SearchProblemException ex) { return ToProblem(ex); }
    }

    [HttpGet("search/{searchId:guid}")]
    public async Task<ActionResult<RecipeImageSearchResponse>> Get(Guid searchId, CancellationToken cancellationToken)
    {
        if (Disabled()) return FeatureDisabled();
        var result = await search.GetAsync(searchId, Requester(), cancellationToken);
        return result is null ? ToProblem(new SearchProblemException(404, "search_not_found", "Search not found", "No search with this ID is visible to you.")) : Ok(result);
    }

    [HttpPost("feedback")]
    public async Task<ActionResult<SearchFeedbackResponse>> Feedback(SearchFeedbackRequest request, CancellationToken cancellationToken)
    {
        if (Disabled()) return FeatureDisabled();
        try { return Ok(await search.RecordFeedbackAsync(request, Requester(), cancellationToken)); }
        catch (SearchProblemException ex) { return ToProblem(ex); }
    }

    private SearchRequester Requester() => new(User.GetUserId(), User.IsAdmin());

    private bool Disabled() => !features.Value.RecipeImageRetrieval && !User.IsAdmin();

    private ObjectResult FeatureDisabled() => ToProblem(new SearchProblemException(403, "feature_disabled", "Recipe-to-image search is not enabled", "Recipe-to-image search is not enabled for this account yet."));

    private ObjectResult ToProblem(SearchProblemException ex)
    {
        var problem = new ProblemDetails
        {
            Type = $"https://api.glazion.app/problems/{ex.Code.Replace('_', '-')}",
            Title = ex.Title,
            Status = ex.Status,
            Detail = ex.Message,
            Instance = HttpContext.Request.Path
        };
        problem.Extensions["code"] = ex.Code;
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
        foreach (var (key, value) in ex.Extensions) problem.Extensions[key] = value;
        return new ObjectResult(problem) { StatusCode = ex.Status, ContentTypes = { "application/problem+json" } };
    }
}
