namespace Glazion.Api.Domain;

public enum UserRole { Admin, User }
public enum UploadStatus { Created, AwaitingUpload, Uploaded, Validating, NeedsReview, Approved, Rejected, Failed, Cancelled }

public sealed class AppUser
{
    public Guid Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public ICollection<CaptureCode> AssignedCodes { get; set; } = new List<CaptureCode>();
    public ICollection<Upload> Uploads { get; set; } = new List<Upload>();
}

public sealed class UserSession
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? RevokedAt { get; set; }
}

public sealed class CaptureCode
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public Guid AssignedUserId { get; set; }
    public AppUser AssignedUser { get; set; } = null!;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ExpiresAt { get; set; }
    public ICollection<CodeRecipe> Recipes { get; set; } = new List<CodeRecipe>();
    public ICollection<Upload> Uploads { get; set; } = new List<Upload>();
}

public sealed class Recipe
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string RecipeJson { get; set; } = "{}";
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public ICollection<CodeRecipe> Codes { get; set; } = new List<CodeRecipe>();
}

public sealed class CodeRecipe
{
    public Guid CaptureCodeId { get; set; }
    public CaptureCode CaptureCode { get; set; } = null!;
    public Guid RecipeId { get; set; }
    public Recipe Recipe { get; set; } = null!;
    public DateTimeOffset AssignedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class Upload
{
    public Guid Id { get; set; }
    public Guid OwnerUserId { get; set; }
    public AppUser OwnerUser { get; set; } = null!;
    public Guid CaptureCodeId { get; set; }
    public CaptureCode CaptureCode { get; set; } = null!;
    public string ObjectKey { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long DeclaredSizeBytes { get; set; }
    public string? DeclaredSha256 { get; set; }
    public long? ActualSizeBytes { get; set; }
    public string? ETag { get; set; }
    public UploadStatus Status { get; set; } = UploadStatus.Created;
    public string? FailureReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UploadedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();
}
