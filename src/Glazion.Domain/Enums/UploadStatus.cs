namespace Glazion.Domain.Enums;
public enum UploadStatus
{
    Created,
    AwaitingUpload,
    Uploaded,
    Validating,
    NeedsReview,
    Approved,
    Rejected,
    Indexing,
    Indexed,
    Failed,
    Cancelled
}
