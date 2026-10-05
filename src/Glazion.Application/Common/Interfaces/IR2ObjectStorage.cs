namespace Glazion.Application.Common.Interfaces;

public sealed record PresignedUpload(
    string Url,
    string ObjectKey,
    DateTimeOffset ExpiresAt,
    IReadOnlyDictionary<string, string> Headers);

public sealed record StoredObject(long Size, string? ETag, string? ContentType);

public interface IR2ObjectStorage
{
    Task<PresignedUpload> CreatePutUrlAsync(string objectKey, string contentType, CancellationToken cancellationToken);
    Task<Uri> CreateGetUrlAsync(string objectKey, CancellationToken cancellationToken);
    Task<StoredObject?> HeadAsync(string objectKey, CancellationToken cancellationToken);
}
