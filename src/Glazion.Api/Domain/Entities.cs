namespace Glazion.Api.Domain;

public enum UserRole { Admin, User }
public enum UploadStatus { Created, AwaitingUpload, Uploaded, Validating, NeedsReview, Approved, Rejected, Failed, Cancelled }
public enum RecipeSourceType { Manual, Imported }
public enum ImageSourceType { UserUpload, Import }
public enum QualityStatus { Pending, Passed, NeedsReview, Failed }
public enum ApprovalStatus { Pending, Approved, Rejected, Superseded }
public enum ChemistryStatus { Missing, Pending, Linked, Invalid }
public enum ImportBatchStatus { Open, Closed }
public enum ImportRecordStatus { Registered, Uploaded, Validated, NeedsReview, Failed }
public enum JobStatus { Queued, Running, Succeeded, Failed, DeadLetter }
public enum RecipeImageRelationship { TestTile, Reference, Variant }
public enum IndexModality { Chemistry, Text, Visual }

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
    public RecipeSourceType SourceType { get; set; } = RecipeSourceType.Manual;
    /// <summary>Provenance pointer for imported recipes, e.g. "{batchId}:{externalRecordId}". Never user-facing.</summary>
    public string? SourceReference { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public ICollection<CodeRecipe> Codes { get; set; } = new List<CodeRecipe>();
    public ICollection<RecipeCalculationResult> CalculationResults { get; set; } = new List<RecipeCalculationResult>();
    public ICollection<RecipeImage> Images { get; set; } = new List<RecipeImage>();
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
    public ImageAsset? ImageAsset { get; set; }
}

/// <summary>
/// Immutable UMF/chemistry snapshot for a recipe. A new calculation (different profile, versions, or inputs)
/// always produces a new row; rows are never updated in place so an indexed image can pin exactly what it used.
/// </summary>
public sealed class RecipeCalculationResult
{
    public Guid Id { get; set; }
    public Guid RecipeId { get; set; }
    public Recipe Recipe { get; set; } = null!;
    public string CalculationProfile { get; set; } = string.Empty;
    public string CalculationVersion { get; set; } = string.Empty;
    public string MaterialAnalysisVersion { get; set; } = string.Empty;
    public string ChemistrySchemaVersion { get; set; } = string.Empty;
    /// <summary>SHA-256 of the canonical input. Same input + same versions = same hash.</summary>
    public string InputHash { get; set; } = string.Empty;
    public string OxideWeightPercentJson { get; set; } = "{}";
    public string RawMolesJson { get; set; } = "{}";
    public decimal FluxTotal { get; set; }
    public string UmfJson { get; set; } = "{}";
    public string OxideGroupsJson { get; set; } = "{}";
    public string RatiosJson { get; set; } = "{}";
    public string WarningsJson { get; set; } = "[]";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class RecipeImage
{
    public Guid RecipeId { get; set; }
    public Recipe Recipe { get; set; } = null!;
    public Guid ImageId { get; set; }
    public ImageAsset Image { get; set; } = null!;
    public RecipeImageRelationship RelationshipType { get; set; } = RecipeImageRelationship.TestTile;
    public bool Verified { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// The canonical image identity. Everything downstream (labels, vectors, search results, feedback) references Id.
/// Exactly one of UploadId / ImportRecordId is set.
/// </summary>
public sealed class ImageAsset
{
    public Guid Id { get; set; }
    public ImageSourceType SourceType { get; set; }
    public Guid? UploadId { get; set; }
    public Upload? Upload { get; set; }
    public Guid? ImportRecordId { get; set; }
    public ImportRecord? ImportRecord { get; set; }
    public Guid? OwnerUserId { get; set; }
    public string TileVariantKey { get; set; } = "white";
    public string OriginalKey { get; set; } = string.Empty;
    public string? DisplayKey { get; set; }
    public string? ThumbnailKey { get; set; }
    public string DeclaredContentType { get; set; } = string.Empty;
    public long DeclaredSizeBytes { get; set; }
    public string? DeclaredSha256 { get; set; }
    public string? Format { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public long? SizeBytes { get; set; }
    public string? Sha256 { get; set; }
    public string? ETag { get; set; }
    public QualityStatus QualityStatus { get; set; } = QualityStatus.Pending;
    public string QualityReasonsJson { get; set; } = "[]";
    public string? QualityPolicyVersion { get; set; }
    public ApprovalStatus ApprovalStatus { get; set; } = ApprovalStatus.Pending;
    public DateTimeOffset? ApprovedAt { get; set; }
    public Guid? ApprovedBy { get; set; }
    public ChemistryStatus ChemistryStatus { get; set; } = ChemistryStatus.Missing;
    public Guid? CalculationResultId { get; set; }
    public RecipeCalculationResult? CalculationResult { get; set; }
    public Guid? DuplicateOfImageId { get; set; }
    public decimal? ConeMin { get; set; }
    public decimal? ConeMax { get; set; }
    public string? Atmosphere { get; set; }
    /// <summary>Controlled labels supplied at ingestion (colourFamily, surface, opacity...). Proposed, not approved, until review.</summary>
    public string LabelsJson { get; set; } = "{}";
    /// <summary>Increments on every label/recipe/approval change. Indexing supersedes an old vector only after a newer SourceVersion is live.</summary>
    public long SourceVersion { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ValidatedAt { get; set; }
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();
    public ICollection<RecipeImage> Recipes { get; set; } = new List<RecipeImage>();
}

public sealed class ImportBatch
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string SourceLabel { get; set; } = "curated_dataset";
    public string DefaultTileVariantKey { get; set; } = "white";
    /// <summary>When true the worker approves images that pass validation cleanly. Never approves NeedsReview. Default false (explicit policy per batch).</summary>
    public bool AutoApprove { get; set; }
    public ImportBatchStatus Status { get; set; } = ImportBatchStatus.Open;
    public Guid CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ClosedAt { get; set; }
    public ICollection<ImportRecord> Records { get; set; } = new List<ImportRecord>();
}

public sealed class ImportRecord
{
    public Guid Id { get; set; }
    public Guid BatchId { get; set; }
    public ImportBatch Batch { get; set; } = null!;
    public string ExternalRecordId { get; set; } = string.Empty;
    public string ObjectKey { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string DeclaredContentType { get; set; } = string.Empty;
    public long DeclaredSizeBytes { get; set; }
    public string? DeclaredSha256 { get; set; }
    public string TileVariantKey { get; set; } = "white";
    public decimal? ConeMin { get; set; }
    public decimal? ConeMax { get; set; }
    public string? Atmosphere { get; set; }
    public string LabelsJson { get; set; } = "{}";
    public Guid? RecipeId { get; set; }
    public string? UmfJson { get; set; }
    public string ChemistryWarningsJson { get; set; } = "[]";
    public ImportRecordStatus Status { get; set; } = ImportRecordStatus.Registered;
    public string? FailureCode { get; set; }
    public string? FailureDetail { get; set; }
    public ImageAsset? ImageAsset { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UploadedAt { get; set; }
}

public sealed class ProcessingJob
{
    public Guid Id { get; set; }
    public string JobType { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    public JobStatus Status { get; set; } = JobStatus.Queued;
    public int Attempts { get; set; }
    public int MaxAttempts { get; set; } = 5;
    public string DedupeKey { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = "{}";
    public string? ErrorCode { get; set; }
    public string? ErrorDetail { get; set; }
    public DateTimeOffset AvailableAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? LeaseExpiresAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// The immutable-ish manifest of what is in the vector index for one entity, one modality, one embedding version.
/// Written only after the vector provider confirms success (plan §12.3). A superseded row keeps its history; the
/// vector it points at has already been deleted.
/// </summary>
public sealed class IndexRecord
{
    public Guid Id { get; set; }
    public string EntityType { get; set; } = "image";
    public Guid EntityId { get; set; }
    public long SourceVersion { get; set; }
    public bool Indexable { get; set; }
    public ApprovalStatus ApprovalStatus { get; set; }
    public IndexModality Modality { get; set; }
    public string? ChemistrySchemaVersion { get; set; }
    public string? ChemistryVectorHash { get; set; }
    public string? CanonicalTextHash { get; set; }
    public string? ImageSha256 { get; set; }
    public string EmbeddingModel { get; set; } = string.Empty;
    public string EmbeddingVersion { get; set; } = string.Empty;
    public string VectorNamespace { get; set; } = string.Empty;
    public string VectorId { get; set; } = string.Empty;
    public string MetadataJson { get; set; } = "{}";
    public DateTimeOffset? IndexedAt { get; set; }
    public DateTimeOffset? SupersededAt { get; set; }
    public string? LastErrorCode { get; set; }
    public string? LastErrorDetail { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
