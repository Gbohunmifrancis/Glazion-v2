using Glazion.Domain.Enums;

namespace Glazion.Domain.Entities;

public sealed class Upload
{
    public Guid Id { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public AppUser OwnerUser { get; private set; } = null!;
    public Guid CaptureCodeId { get; private set; }
    public CaptureCode CaptureCode { get; private set; } = null!;
    public Guid? RecipeId { get; private set; }
    public Recipe? Recipe { get; private set; }
    public string ObjectKey { get; private set; } = string.Empty;
    public string OriginalFileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public long DeclaredSizeBytes { get; private set; }
    public string? DeclaredSha256 { get; private set; }
    public long? ActualSizeBytes { get; private set; }
    public string? ETag { get; private set; }
    public UploadStatus Status { get; private set; }
    public string? FailureReason { get; private set; }
    public string? ReviewNote { get; private set; }
    public Guid? ReviewedByUserId { get; private set; }
    public DateTimeOffset? ReviewedAt { get; private set; }
    public string IdempotencyKey { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UploadedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public Guid ConcurrencyStamp { get; private set; }

    private Upload() { }

    public static Upload Create(
        Guid ownerUserId,
        Guid captureCodeId,
        string objectKey,
        string originalFileName,
        string contentType,
        long declaredSizeBytes,
        string? declaredSha256,
        string idempotencyKey,
        Guid? recipeId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(objectKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(originalFileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);

        return new Upload
        {
            Id = Guid.NewGuid(),
            OwnerUserId = ownerUserId,
            CaptureCodeId = captureCodeId,
            RecipeId = recipeId,
            ObjectKey = objectKey,
            OriginalFileName = originalFileName,
            ContentType = contentType,
            DeclaredSizeBytes = declaredSizeBytes,
            DeclaredSha256 = declaredSha256,
            IdempotencyKey = idempotencyKey,
            Status = UploadStatus.AwaitingUpload,
            CreatedAt = DateTimeOffset.UtcNow,
            ConcurrencyStamp = Guid.NewGuid()
        };
    }

    public void MarkUploaded(long actualSizeBytes, string? etag)
    {
        Status = UploadStatus.Uploaded;
        ActualSizeBytes = actualSizeBytes;
        ETag = etag;
        UploadedAt = DateTimeOffset.UtcNow;
        CompletedAt = DateTimeOffset.UtcNow;
        ConcurrencyStamp = Guid.NewGuid();
    }

    public void Approve(Guid reviewerUserId, string? note)
    {
        Status = UploadStatus.Approved;
        ReviewedByUserId = reviewerUserId;
        ReviewNote = note?.Trim();
        ReviewedAt = DateTimeOffset.UtcNow;
        ConcurrencyStamp = Guid.NewGuid();
    }

    public void Reject(Guid reviewerUserId, string reason)
    {
        Status = UploadStatus.Rejected;
        FailureReason = reason.Trim();
        ReviewedByUserId = reviewerUserId;
        ReviewNote = reason.Trim();
        ReviewedAt = DateTimeOffset.UtcNow;
        ConcurrencyStamp = Guid.NewGuid();
    }

    public void Cancel()
    {
        Status = UploadStatus.Cancelled;
        ConcurrencyStamp = Guid.NewGuid();
    }

    public void MarkFailed(string reason)
    {
        Status = UploadStatus.Failed;
        FailureReason = reason;
        ConcurrencyStamp = Guid.NewGuid();
    }
}
