namespace Glazion.Application.Features.Admin.CaptureCodes.DTOs;

public sealed record CaptureCodeDto(
    Guid Id,
    string? PlainCode,         // Only populated on creation
    string MaskedSuffix,
    Guid AssignedUserId,
    string AssignedUsername,
    string? LabelPrefix,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset? RevokedAt,
    int RecipeCount);
