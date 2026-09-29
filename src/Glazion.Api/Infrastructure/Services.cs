using System.Security.Claims;
using System.Security.Cryptography;
using Amazon.S3;
using Amazon.S3.Model;
using Glazion.Api.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Glazion.Api.Infrastructure;

public sealed class R2Options
{
    public string ServiceUrl { get; set; } = string.Empty;
    public string Region { get; set; } = "auto";
    public string AccessKey { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
    public string Bucket { get; set; } = string.Empty;
    public int PresignedUploadMinutes { get; set; } = 15;
    public int PresignedReadMinutes { get; set; } = 10;
}

public sealed class UploadOptions
{
    public long MaxBytes { get; set; } = 15 * 1024 * 1024;
    public string[] AllowedContentTypes { get; set; } = ["image/jpeg", "image/png", "image/webp"];
}

public sealed class SessionOptions
{
    public int LifetimeHours { get; set; } = 24;
}

public interface IPasswordService
{
    string Hash(string password);
    bool Verify(string password, string encodedHash);
}

public sealed class PasswordService : IPasswordService
{
    private const int Iterations = 120_000;
    private const int SaltSize = 16;
    private const int KeySize = 32;

    public string Hash(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
        return $"v1.{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(key)}";
    }

    public bool Verify(string password, string encodedHash)
    {
        try
        {
            var parts = encodedHash.Split('.', 4);
            if (parts.Length != 4 || parts[0] != "v1" || !int.TryParse(parts[1], out var iterations)) return false;
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException) { return false; }
    }
}

public static class TokenService
{
    public static string CreateToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    public static string HashToken(string token) => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token))).ToLowerInvariant();
}

public sealed record PresignedUpload(string Url, string ObjectKey, DateTimeOffset ExpiresAt, IReadOnlyDictionary<string, string> Headers);
public sealed record StoredObject(long Size, string? ETag, string? ContentType);

public interface IR2ObjectStorage
{
    Task<PresignedUpload> CreatePutUrlAsync(string objectKey, string contentType, CancellationToken cancellationToken);
    Task<Uri> CreateGetUrlAsync(string objectKey, CancellationToken cancellationToken);
    Task<StoredObject?> HeadAsync(string objectKey, CancellationToken cancellationToken);
}

public sealed class R2ObjectStorage : IR2ObjectStorage
{
    private readonly IAmazonS3 _client;
    private readonly R2Options _options;

    public R2ObjectStorage(IAmazonS3 client, IOptions<R2Options> options)
    {
        _client = client;
        _options = options.Value;
    }

    public Task<PresignedUpload> CreatePutUrlAsync(string objectKey, string contentType, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        var expires = DateTime.UtcNow.AddMinutes(_options.PresignedUploadMinutes);
        var request = new GetPreSignedUrlRequest
        {
            BucketName = _options.Bucket,
            Key = objectKey,
            Verb = HttpVerb.PUT,
            Expires = expires,
            ContentType = contentType
        };
        var url = _client.GetPreSignedURL(request);
        return Task.FromResult(new PresignedUpload(url, objectKey, new DateTimeOffset(expires), new Dictionary<string, string> { ["Content-Type"] = contentType }));
    }

    public Task<Uri> CreateGetUrlAsync(string objectKey, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        var request = new GetPreSignedUrlRequest
        {
            BucketName = _options.Bucket,
            Key = objectKey,
            Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow.AddMinutes(_options.PresignedReadMinutes)
        };
        return Task.FromResult(new Uri(_client.GetPreSignedURL(request)));
    }

    public async Task<StoredObject?> HeadAsync(string objectKey, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        try
        {
            var result = await _client.GetObjectMetadataAsync(new GetObjectMetadataRequest { BucketName = _options.Bucket, Key = objectKey }, cancellationToken);
            return new StoredObject(result.ContentLength, result.ETag, result.Headers.ContentType);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    private void EnsureConfigured()
    {
        if (string.IsNullOrWhiteSpace(_options.ServiceUrl) || string.IsNullOrWhiteSpace(_options.AccessKey) || string.IsNullOrWhiteSpace(_options.SecretKey) || string.IsNullOrWhiteSpace(_options.Bucket))
            throw new InvalidOperationException("R2 is not configured. Set R2__ServiceUrl, R2__AccessKey, R2__SecretKey, and R2__Bucket.");
    }
}

public sealed class SessionAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private readonly GlazionDbContext _db;

    public SessionAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, System.Text.Encodings.Web.UrlEncoder encoder, ISystemClock clock, GlazionDbContext db)
        : base(options, logger, encoder, clock) => _db = db;

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("Authorization", out var header) || !header.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return AuthenticateResult.NoResult();

        var raw = header.ToString()[7..].Trim();
        if (raw.Length < 20) return AuthenticateResult.Fail("Invalid session token");
        var hash = TokenService.HashToken(raw);
        var session = await _db.Sessions.AsNoTracking().Include(x => x.User)
            .SingleOrDefaultAsync(x => x.TokenHash == hash && x.RevokedAt == null && x.ExpiresAt > DateTimeOffset.UtcNow, Context.RequestAborted);
        if (session is null || !session.User.IsActive) return AuthenticateResult.Fail("Invalid or expired session");

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, session.User.Id.ToString()),
            new Claim(ClaimTypes.Name, session.User.Username),
            new Claim(ClaimTypes.Role, session.User.Role.ToString())
        };
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name)), Scheme.Name));
    }
}
