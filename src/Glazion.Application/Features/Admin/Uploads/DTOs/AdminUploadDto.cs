using Glazion.Domain.Enums;

namespace Glazion.Application.Features.Admin.Uploads.DTOs;

public sealed record AdminUploadDto(
    Guid Id,
    Guid OwnerUserId,
    string OwnerUsername,
    Guid CaptureCodeId,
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
    DateTimeOffset? ReviewedAt,
    Uri? DownloadUrl,
    Guid? RecipeId,
    string? RecipeName);
