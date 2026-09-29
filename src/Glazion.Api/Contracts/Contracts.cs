using Glazion.Api.Domain;
using Glazion.Api.Infrastructure;

namespace Glazion.Api.Contracts;

public sealed record LoginRequest(string Username, string Password);
public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt, Guid UserId, string Username, UserRole Role);
public sealed record CreateUserRequest(string Username, string Password, string DisplayName);
public sealed record CreateUserResponse(Guid Id, string Username, string DisplayName, UserRole Role, DateTimeOffset CreatedAt);
public sealed record CreateCodeRequest(Guid UserId, DateTimeOffset? ExpiresAt);
public sealed record CodeResponse(Guid Id, string Code, Guid UserId, bool IsActive, DateTimeOffset CreatedAt, DateTimeOffset? ExpiresAt);
public sealed record CreateRecipeRequest(string Name, string? Description, string RecipeJson);
public sealed record RecipeResponse(Guid Id, string Name, string Description, string RecipeJson, bool IsActive);
public sealed record AssignRecipesRequest(IReadOnlyCollection<Guid> RecipeIds);
public sealed record CaptureContextResponse(CodeResponse Code, IReadOnlyCollection<RecipeResponse> Recipes);
public sealed record CreateUploadRequest(Guid CaptureCodeId, string FileName, string ContentType, long SizeBytes, string? Sha256);
public sealed record UploadResponse(Guid Id, UploadStatus Status, string ObjectKey, string FileName, string ContentType, long DeclaredSizeBytes, DateTimeOffset CreatedAt, DateTimeOffset? UploadedAt, DateTimeOffset? CompletedAt, string? FailureReason, Uri? DownloadUrl);
public sealed record PresignResponse(Guid UploadId, string Method, string Url, string ObjectKey, DateTimeOffset ExpiresAt, IReadOnlyDictionary<string, string> Headers);
public sealed record CompleteUploadRequest(string? Sha256);
public sealed record AdminOverviewResponse(int Users, int ActiveCodes, int Recipes, int Uploads, int PendingUploads);

public static class ContractValidation
{
    public static void ValidateCredentials(string username, string password)
    {
        if (string.IsNullOrWhiteSpace(username) || username.Length > 80) throw new ArgumentException("Username is required and must be at most 80 characters.");
        if (string.IsNullOrWhiteSpace(password) || password.Length < 8 || password.Length > 256) throw new ArgumentException("Password must be between 8 and 256 characters.");
    }

    public static void ValidateUpload(string fileName, string contentType, long sizeBytes, UploadOptions options)
    {
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Length > 255) throw new ArgumentException("A valid file name is required.");
        if (!options.AllowedContentTypes.Contains(contentType, StringComparer.OrdinalIgnoreCase)) throw new ArgumentException("Unsupported content type.");
        if (sizeBytes <= 0 || sizeBytes > options.MaxBytes) throw new ArgumentException($"File size must be between 1 byte and {options.MaxBytes} bytes.");
    }
}
