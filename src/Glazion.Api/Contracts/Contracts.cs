using Glazion.Api.Domain;
using Glazion.Api.Infrastructure;

namespace Glazion.Api.Contracts;

// ---- v2 core contract ----
// Mirrors @glazion/types (Realdiamond/glazion packages/types/src/index.ts) field for field; enums travel as numbers.
// Fields the clients do not know yet are additive and listed after the mirrored ones.

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, string? NextCursor);

public sealed record LoginCommand(string Username, string Password);
public sealed record AuthTokensResult(string AccessToken, string RefreshToken, int ExpiresInSeconds);
public sealed record LoginResult(AuthTokensResult Tokens, Guid UserId, string Username, string? DisplayName, UserRole Role, AccountStatus AccountStatus);
public sealed record RefreshCommand(string RefreshToken);
public sealed record RegisterRequest(string DisplayName, string Username, string Email, string Password);
public sealed record RegisterResult(Guid UserId, AccountStatus AccountStatus);

public sealed record CurrentUserDto(Guid Id, string Username, string? DisplayName, UserRole Role, AccountStatus AccountStatus, DateTimeOffset CreatedAt, string? Email, string? ParticipantCode);
public sealed record UserDto(Guid Id, string Username, string? DisplayName, UserRole Role, AccountStatus AccountStatus, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, string? Email, string? ParticipantCode);
public sealed record CreateUserRequest(string Username, string Password, string? DisplayName, string? ParticipantCode, string? Email);
public sealed record UpdateUserRequest(string? ParticipantCode, string? DisplayName);
public sealed record SetStatusRequest(AccountStatus Status);

/// <summary>recipeJson is null when no structured recipe is attached (the admin app shows "—").</summary>
public sealed record RecipeDto(Guid Id, string Name, string Description, string? RecipeJson, bool IsActive, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    string? Code, string? BaseCode, int? RecipeNumber, string AdditionsJson, string? OutcomeNote);
public sealed record CreateRecipeRequest(string Name, string? Description, string? RecipeJson);
public sealed record UpdateRecipeDetailsRequest(string? Name, string? Description, bool? IsActive);

public sealed record CaptureCodeDto(Guid Id, string? PlainCode, string MaskedSuffix, Guid AssignedUserId, string? AssignedUsername, string? LabelPrefix, bool IsActive,
    DateTimeOffset CreatedAt, DateTimeOffset? ExpiresAt, DateTimeOffset? RevokedAt, int RecipeCount);
public sealed record CreateCodeRequest(Guid AssignedUserId, string? LabelPrefix, Guid? InstructionVersionId, Guid? DefaultTileVariantId, DateTimeOffset? ExpiresAt);
public sealed record AssignRecipesRequest(IReadOnlyCollection<Guid> RecipeIds);
public sealed record CaptureContextDto(Guid CodeId, string MaskedSuffix, string? LabelPrefix, DateTimeOffset? ExpiresAt, IReadOnlyList<RecipeDto> Recipes);

public sealed record CreateUploadRequest(Guid CaptureCodeId, string? FileName, string? ContentType, long SizeBytes, string? Sha256, Guid? RecipeId, string? RecipeCode);
public sealed record UploadDto(Guid Id, UploadStatus Status, string ObjectKey, string FileName, string ContentType, long DeclaredSizeBytes, long? ActualSizeBytes,
    string? FailureReason, string? ReviewNote, DateTimeOffset CreatedAt, DateTimeOffset? UploadedAt, DateTimeOffset? CompletedAt, DateTimeOffset? ReviewedAt, Uri? DownloadUrl,
    Guid? RecipeId, string? RecipeName, string? RecipeCode, Guid? ImageId, string? NextAction, Uri? ThumbnailUrl);
public sealed record AdminUploadDto(Guid Id, Guid OwnerUserId, string? OwnerUsername, Guid CaptureCodeId, UploadStatus Status, string ObjectKey, string FileName, string ContentType,
    long DeclaredSizeBytes, long? ActualSizeBytes, string? FailureReason, string? ReviewNote, DateTimeOffset CreatedAt, DateTimeOffset? UploadedAt, DateTimeOffset? ReviewedAt, Uri? DownloadUrl,
    Guid? RecipeId, string? RecipeName, string? RecipeCode, Guid? ImageId, QualityStatus? QualityStatus, Uri? ThumbnailUrl);
/// <summary>PresignDto.</summary>
public sealed record PresignResponse(Guid UploadId, string Method, string Url, string ObjectKey, DateTimeOffset ExpiresAt, IReadOnlyDictionary<string, string> Headers);
public sealed record CompleteUploadRequest(string? Sha256);
public sealed record RejectUploadRequest(string? Reason);

public sealed record OverviewDto(int TotalUsers, int ActiveCaptureCodes, int ActiveRecipes, int TotalUploads, int PendingReview);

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
    long SourceVersion, DateTimeOffset CreatedAt, DateTimeOffset? ValidatedAt, Uri? DownloadUrl,
    Uri? DisplayUrl, Uri? ThumbnailUrl, System.Text.Json.JsonElement? QualityMetrics, DateTimeOffset? DerivativesCreatedAt);

public sealed record BackfillDerivativesRequest(IReadOnlyList<Guid>? ImageIds, bool? Regenerate);
public sealed record BackfillDerivativesResponse(int Enqueued);

/// <summary>ApproveRequest { note }; recipeId is additive (attach and verify the recipe the curator confirms).</summary>
public sealed record ApproveUploadRequest(string? Note, Guid? RecipeId);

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
public sealed record BaseGlazeResponse(Guid Id, string Code, string ParticipantCode, int BaseNumber, string Name, string Description, IReadOnlyList<MaterialRow> Formulation, string? DerivedFromBaseCode, string? ChangeNote, int VariationCount, int? NextRecipeNumber, DateTimeOffset CreatedAt, IReadOnlyList<RecipeDto>? Recipes);
