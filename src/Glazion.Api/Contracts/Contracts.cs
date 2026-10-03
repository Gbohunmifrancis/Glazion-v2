using Glazion.Api.Domain;
using Glazion.Api.Infrastructure;

namespace Glazion.Api.Contracts;

public sealed record LoginRequest(string Username, string Password);
public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt, Guid UserId, string Username, UserRole Role);
public sealed record CreateUserRequest(string Username, string Password, string DisplayName, string? ParticipantCode);
public sealed record UpdateUserRequest(string? ParticipantCode, string? DisplayName, bool? IsActive);
public sealed record CreateUserResponse(Guid Id, string Username, string DisplayName, UserRole Role, DateTimeOffset CreatedAt, string? ParticipantCode, bool IsActive);
public sealed record CreateCodeRequest(Guid UserId, DateTimeOffset? ExpiresAt);
public sealed record CodeResponse(Guid Id, string Code, Guid UserId, bool IsActive, DateTimeOffset CreatedAt, DateTimeOffset? ExpiresAt);
public sealed record CreateRecipeRequest(string Name, string? Description, string RecipeJson);
public sealed record RecipeResponse(Guid Id, string Name, string Description, string RecipeJson, bool IsActive, string? Code, string? BaseCode, int? RecipeNumber, string AdditionsJson, string? OutcomeNote);
public sealed record AssignRecipesRequest(IReadOnlyCollection<Guid> RecipeIds);
public sealed record CaptureContextResponse(CodeResponse Code, IReadOnlyCollection<RecipeResponse> Recipes);
public sealed record CreateUploadRequest(Guid CaptureCodeId, string FileName, string ContentType, long SizeBytes, string? Sha256, string? RecipeCode);
public sealed record UploadResponse(Guid Id, UploadStatus Status, string ObjectKey, string FileName, string ContentType, long DeclaredSizeBytes, DateTimeOffset CreatedAt, DateTimeOffset? UploadedAt, DateTimeOffset? CompletedAt, string? FailureReason, Uri? DownloadUrl, Guid? ImageId, string? NextAction, string? RecipeCode);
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

// ---- Image identity ----
public sealed record RecipeLinkResponse(Guid RecipeId, string RecipeName, string? RecipeCode, RecipeImageRelationship RelationshipType, bool Verified);
public sealed record CalculationSnapshotResponse(Guid Id, Guid RecipeId, string CalculationProfile, string CalculationVersion, string MaterialAnalysisVersion, string ChemistrySchemaVersion, string InputHash, decimal FluxTotal, string UmfJson, string WarningsJson);
public sealed record ImageAssetResponse(
    Guid ImageId, ImageSourceType SourceType, Guid? UploadId, Guid? ImportRecordId, string? ExternalRecordId, Guid? OwnerUserId,
    string TileVariantKey, string OriginalKey, string? DisplayKey, string? ThumbnailKey,
    string? Format, int? Width, int? Height, long? SizeBytes, string? Sha256,
    QualityStatus QualityStatus, string QualityReasonsJson, string? QualityPolicyVersion,
    ApprovalStatus ApprovalStatus, DateTimeOffset? ApprovedAt,
    ChemistryStatus ChemistryStatus, CalculationSnapshotResponse? Chemistry, IReadOnlyCollection<RecipeLinkResponse> Recipes,
    Guid? DuplicateOfImageId, decimal? ConeMin, decimal? ConeMax, string? Atmosphere, string LabelsJson,
    long SourceVersion, DateTimeOffset CreatedAt, DateTimeOffset? ValidatedAt, Uri? DownloadUrl);

public sealed record ApproveUploadRequest(Guid? RecipeId, string? Notes);

// ---- Bulk import ----
public sealed record CreateImportBatchRequest(string Name, string? SourceLabel, string? DefaultTileVariantKey, bool AutoApprove);
public sealed record ImportBatchCounts(int Total, int Registered, int Uploaded, int Validated, int NeedsReview, int Failed, int Approved, int Indexed, int ChemistryLinked, int ChemistryMissing, int ChemistryInvalid);
public sealed record ImportBatchResponse(Guid Id, string Name, string SourceLabel, string DefaultTileVariantKey, bool AutoApprove, ImportBatchStatus Status, Guid CreatedBy, DateTimeOffset CreatedAt, DateTimeOffset? ClosedAt, ImportBatchCounts Counts);

/// <summary>One manifest line. The server generates the object key; sizeBytes/sha256 are declarations to be verified.</summary>
public sealed record ImportManifestRow(
    string ExternalRecordId, string FileName, string ContentType, long SizeBytes, string? Sha256,
    string? TileVariantKey, decimal? ConeMin, decimal? ConeMax, string? Atmosphere,
    Dictionary<string, string>? Labels, Guid? RecipeId, System.Text.Json.JsonElement? Umf, string? RecipeCode = null);
public sealed record RegisterImportRecordsRequest(IReadOnlyList<ImportManifestRow> Records);
public sealed record ImportRecordRegistration(string ExternalRecordId, bool Accepted, ImportRecordStatus? Status, string? ObjectKey, PresignResponse? Upload, IReadOnlyList<string> Errors, IReadOnlyList<string> Warnings);
public sealed record RegisterImportRecordsResponse(Guid BatchId, IReadOnlyList<ImportRecordRegistration> Records);
public sealed record CompleteImportRecordsRequest(IReadOnlyList<string> ExternalRecordIds);
public sealed record ImportRecordCompletion(string ExternalRecordId, ImportRecordStatus Status, Guid? ImageId, string? Error);
public sealed record CompleteImportRecordsResponse(Guid BatchId, IReadOnlyList<ImportRecordCompletion> Records);
public sealed record ImportRecordResponse(Guid Id, string ExternalRecordId, string ObjectKey, ImportRecordStatus Status, string? FailureCode, string? FailureDetail, Guid? ImageId, QualityStatus? QualityStatus, ApprovalStatus? ApprovalStatus, ChemistryStatus? ChemistryStatus, string ChemistryWarningsJson, DateTimeOffset CreatedAt, DateTimeOffset? UploadedAt);

// ---- Lab codes: base-glaze register and coded variations ----
public sealed record RegisterBaseGlazeRequest(string? ParticipantCode, Guid? UserId, string Name, string? Description, IReadOnlyList<MaterialRow> Formulation, string? DerivedFromBaseCode, string? ChangeNote);
public sealed record RegisterVariationRequest(string Name, string? Description, IReadOnlyList<MaterialRow>? Additions);
public sealed record UpdateRecipeRequest(string? OutcomeNote, bool? IsActive);
public sealed record BaseGlazeResponse(Guid Id, string Code, string ParticipantCode, int BaseNumber, string Name, string Description, IReadOnlyList<MaterialRow> Formulation, string? DerivedFromBaseCode, string? ChangeNote, int VariationCount, int? NextRecipeNumber, DateTimeOffset CreatedAt, IReadOnlyList<RecipeResponse>? Recipes);
