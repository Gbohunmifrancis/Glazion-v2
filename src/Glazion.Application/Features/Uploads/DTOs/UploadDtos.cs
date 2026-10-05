using Glazion.Domain.Enums;

namespace Glazion.Application.Features.Uploads.DTOs;

public sealed record UploadDto(
    Guid Id,
    UploadStatus Status,
    string ObjectKey,
    string FileName,
    string ContentType,
    long DeclaredSizeBytes,
    long? ActualSizeBytes,
    string? FailureReason,
    string? ReviewNote,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UploadedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? ReviewedAt,
    Uri? DownloadUrl,
    Guid? RecipeId,
    string? RecipeName);

public sealed record PresignDto(
    Guid UploadId,
    string Method,
    string Url,
    string ObjectKey,
    DateTimeOffset ExpiresAt,
    IReadOnlyDictionary<string, string> Headers);
