using System.Text.Json;

namespace Glazion.Api.Retrieval;

// Request (plan §10.1–10.3). All fields optional at the type level so validation returns field-level problems, not 415s.
public sealed record RecipeImageSearchRequest(SearchQueryInput? Query, SearchFiringInput? Firing, SearchFiltersInput? Filters, int? TopK, bool? IncludeRecipeMetadata);

public sealed record SearchQueryInput(
    string? Type,
    JsonElement? Umf,
    JsonElement? OxideWeightPercent,
    string? CalculationProfile,
    string? CalculationVersion,
    Guid? RecipeId,
    string? RecipeCode,
    string? Name,
    IReadOnlyList<RawMaterialInput>? Materials);

public sealed record RawMaterialInput(string? RawName, decimal? Amount, string? Unit);

/// <summary>Strict = hard filter on cone overlap and atmosphere (plan §11.6). Otherwise firing only affects the score.</summary>
public sealed record SearchFiringInput(decimal? ConeMin, decimal? ConeMax, string? Atmosphere, bool? Strict);

/// <summary>TileVariantKeys is a hard filter. Surface, opacity and colour family are soft preferences.</summary>
public sealed record SearchFiltersInput(IReadOnlyList<string>? TileVariantKeys, IReadOnlyList<string>? Surface, IReadOnlyList<string>? Opacity, IReadOnlyList<string>? ColourFamily);

public sealed record SearchFeedbackRequest(Guid SearchId, Guid ImageId, string? Feedback, string? Note);

// Response (plan §10.4), with additive diagnostic fields.
public sealed record RecipeImageSearchResponse(
    Guid SearchId, SearchQuerySummary Query, SearchRankerSummary Ranker,
    IReadOnlyList<SearchResultItem> Items, IReadOnlyList<string> Warnings, DateTimeOffset CreatedAt);

public sealed record SearchQuerySummary(string Type, string InputHash, string? CalculationProfile, string? RecipeCode);
public sealed record SearchRankerSummary(string Version, int CandidateCount, int ReturnedCount, double MinimumConfidence);

public sealed record SearchResultItem(
    int Rank,
    string ResultType,
    Guid ImageId,
    Uri? DisplayUrl,
    Uri? ThumbnailUrl,
    double Score,
    string ConfidenceBand,
    SearchScoreBreakdown ScoreBreakdown,
    IReadOnlyList<string> MatchedFields,
    SearchTileSummary Tile,
    SearchFiringSummary Firing,
    SearchSourceSummary Source,
    IReadOnlyList<string> Limitations);

/// <summary>The four ranked dimensions plus the components behind them, so rank changes are diagnosable (plan §11.5).</summary>
public sealed record SearchScoreBreakdown(
    double? ChemistrySimilarity, double? FiringCompatibility, double? LabelOrTextSimilarity, double? ImageSimilarity,
    double? ChemistryCosine, double? ChemistryDistance, double? ChemistryCoverage, double? TextSimilarity, double? LabelMatch);

public sealed record SearchTileSummary(string Variant, string? Surface, string? Opacity, string? ColourFamily);
public sealed record SearchFiringSummary(decimal? ConeMin, decimal? ConeMax, string? Atmosphere);
/// <summary>MetadataVisibility is "image_only" unless the requester may see the linked recipe and asked for it.</summary>
public sealed record SearchSourceSummary(string RecordType, Guid? RecipeId, string? RecipeCode, string MetadataVisibility);

public sealed record SearchFeedbackResponse(Guid Id, Guid SearchId, Guid ImageId, string Feedback, string? Note, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record SearchRequester(Guid UserId, bool IsAdmin);

/// <summary>A request the API refuses with a typed problem (RFC 7807) rather than a partial or fabricated result.</summary>
public sealed class SearchProblemException(int status, string code, string title, string detail, IDictionary<string, object?>? extensions = null) : Exception(detail)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
    public string Title { get; } = title;
    public IDictionary<string, object?> Extensions { get; } = extensions ?? new Dictionary<string, object?>();
}
