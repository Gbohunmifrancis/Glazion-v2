using Glazion.Application.Features.Admin.Recipes.DTOs;

namespace Glazion.Application.Features.CaptureContext.DTOs;

public sealed record CaptureContextDto(
    Guid CodeId,
    string MaskedSuffix,
    string? LabelPrefix,
    DateTimeOffset? ExpiresAt,
    IReadOnlyCollection<RecipeDto> Recipes);
