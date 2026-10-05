namespace Glazion.Application.Features.Uploads.Options;

public sealed class UploadPolicyOptions
{
    public long MaxBytes { get; set; } = 15 * 1024 * 1024;
    public string[] AllowedContentTypes { get; set; } = ["image/jpeg", "image/png", "image/webp"];
}
