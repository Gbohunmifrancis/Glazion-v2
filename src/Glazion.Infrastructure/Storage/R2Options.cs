namespace Glazion.Infrastructure.Storage;

public sealed class R2Options
{
    public bool UseR2 { get; set; }
    public string AccountId { get; set; } = string.Empty;
    public string AccessKeyId { get; set; } = string.Empty;
    public string SecretAccessKey { get; set; } = string.Empty;
    public string BucketName { get; set; } = string.Empty;
    public string PublicBaseUrl { get; set; } = string.Empty;
    public string KeyPrefix { get; set; } = "uploads";
    public int PresignedUploadMinutes { get; set; } = 15;
    public int PresignedReadMinutes { get; set; } = 10;
    
    public string ServiceUrl => string.IsNullOrWhiteSpace(AccountId) 
        ? "http://127.0.0.1:9000" 
        : $"https://{AccountId}.r2.cloudflarestorage.com";
}
