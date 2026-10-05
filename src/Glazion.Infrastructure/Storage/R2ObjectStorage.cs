using Amazon.S3;
using Amazon.S3.Model;
using Glazion.Application.Common.Interfaces;
using Microsoft.Extensions.Options;

namespace Glazion.Infrastructure.Storage;

public sealed class R2ObjectStorage(IAmazonS3 client, IOptions<R2Options> options) : IR2ObjectStorage
{
    private readonly R2Options _options = options.Value;

    public Task<PresignedUpload> CreatePutUrlAsync(string objectKey, string contentType, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        var expires = DateTime.UtcNow.AddMinutes(_options.PresignedUploadMinutes);
        var request = new GetPreSignedUrlRequest
        {
            BucketName = _options.BucketName,
            Key = objectKey,
            Verb = HttpVerb.PUT,
            Expires = expires,
            ContentType = contentType
        };
        var url = client.GetPreSignedURL(request);
        return Task.FromResult(new PresignedUpload(
            url, request.Key,
            new DateTimeOffset(expires),
            new Dictionary<string, string> { ["Content-Type"] = contentType }));
    }

    public Task<Uri> CreateGetUrlAsync(string objectKey, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        
        if (!string.IsNullOrWhiteSpace(_options.PublicBaseUrl))
        {
            return Task.FromResult(new Uri($"{_options.PublicBaseUrl.TrimEnd('/')}/{objectKey}"));
        }

        var request = new GetPreSignedUrlRequest
        {
            BucketName = _options.BucketName,
            Key = objectKey,
            Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow.AddMinutes(_options.PresignedReadMinutes)
        };
        return Task.FromResult(new Uri(client.GetPreSignedURL(request)));
    }

    public async Task<StoredObject?> HeadAsync(string objectKey, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        try
        {
            var result = await client.GetObjectMetadataAsync(
                new GetObjectMetadataRequest { BucketName = _options.BucketName, Key = objectKey },
                cancellationToken);
            return new StoredObject(result.ContentLength, result.ETag, result.Headers.ContentType);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    private void EnsureConfigured()
    {
        if (string.IsNullOrWhiteSpace(_options.AccountId) && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("R2__AccountId")))
        {
            // Fallback for local minio testing logic if needed, but we enforce the basic fields:
            if (string.IsNullOrWhiteSpace(_options.ServiceUrl))
                 throw new InvalidOperationException("R2 is missing AccountId or ServiceUrl.");
        }
            
        if (string.IsNullOrWhiteSpace(_options.AccessKeyId)
            || string.IsNullOrWhiteSpace(_options.SecretAccessKey)
            || string.IsNullOrWhiteSpace(_options.BucketName))
            throw new InvalidOperationException(
                "R2 is not fully configured. Ensure R2:AccessKeyId, R2:SecretAccessKey, and R2:BucketName are set.");
    }
}
