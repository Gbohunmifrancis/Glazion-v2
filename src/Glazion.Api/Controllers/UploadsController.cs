using Glazion.Api.Contracts;
using Glazion.Api.Data;
using Glazion.Api.Domain;
using Glazion.Api.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Glazion.Api.Controllers;

[ApiController]
[Route("api/v1/uploads")]
[Authorize]
public sealed class UploadsController(GlazionDbContext db, IR2ObjectStorage storage, IImageIngestionService ingestion, LabCodeService labCodes, IOptions<UploadOptions> uploadOptions, ILogger<UploadsController> logger) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<UploadResponse>> Create(CreateUploadRequest request, CancellationToken cancellationToken)
    {
        ContractValidation.ValidateUpload(request.FileName, request.ContentType, request.SizeBytes, uploadOptions.Value);
        var userId = User.GetUserId();
        var code = await db.CaptureCodes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.CaptureCodeId && x.AssignedUserId == userId && x.IsActive && (x.ExpiresAt == null || x.ExpiresAt > DateTimeOffset.UtcNow), cancellationToken);
        if (code is null) return BadRequest(new { error = "Capture code is not active or is not assigned to this user." });

        // The recipe code written on the tile. It must be a variation this participant owns, or a recipe assigned to the capture code.
        Recipe? recipe = null;
        if (!string.IsNullOrWhiteSpace(request.RecipeCode))
        {
            recipe = await labCodes.FindByCodeAsync(request.RecipeCode, cancellationToken);
            if (recipe is null || !recipe.IsActive) return BadRequest(new { error = $"Recipe code '{request.RecipeCode}' was not found.", code = "recipe_code_not_found" });
            var permitted = recipe.OwnerUserId == userId || await db.CodeRecipes.AnyAsync(x => x.CaptureCodeId == code.Id && x.RecipeId == recipe.Id, cancellationToken);
            if (!permitted) return BadRequest(new { error = $"Recipe {recipe.Code} is not yours and is not assigned to this capture code.", code = "recipe_code_not_permitted" });
        }

        var uploadId = Guid.CreateVersion7();
        var contentType = request.ContentType.ToLowerInvariant();
        var entity = new Upload
        {
            Id = uploadId,
            OwnerUserId = userId,
            CaptureCodeId = code.Id,
            RecipeId = recipe?.Id,
            Recipe = recipe,
            ObjectKey = ObjectKeyPolicy.UploadOriginal(uploadId, contentType),
            OriginalFileName = Path.GetFileName(request.FileName),
            ContentType = contentType,
            DeclaredSizeBytes = request.SizeBytes,
            DeclaredSha256 = request.Sha256,
            Status = UploadStatus.AwaitingUpload
        };
        db.Uploads.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return CreatedAtAction(nameof(Get), new { uploadId }, ToResponse(entity, null));
    }

    [HttpPost("{uploadId:guid}/presign")]
    public async Task<ActionResult<PresignResponse>> Presign(Guid uploadId, CancellationToken cancellationToken)
    {
        var upload = await db.Uploads.AsNoTracking().SingleOrDefaultAsync(x => x.Id == uploadId && x.OwnerUserId == User.GetUserId(), cancellationToken);
        if (upload is null) return NotFound();
        if (upload.Status != UploadStatus.AwaitingUpload) return Conflict(new { error = $"Upload cannot be presigned from state {upload.Status}." });
        var metadata = new Dictionary<string, string> { ["upload-id"] = upload.Id.ToString("D"), ["schema-version"] = ObjectKeyPolicy.SchemaVersion };
        var signed = await storage.CreatePutUrlAsync(upload.ObjectKey, upload.ContentType, metadata, cancellationToken);
        return Ok(new PresignResponse(upload.Id, "PUT", signed.Url, signed.ObjectKey, signed.ExpiresAt, signed.Headers));
    }

    [HttpPost("{uploadId:guid}/complete")]
    public async Task<ActionResult<UploadResponse>> Complete(Guid uploadId, CompleteUploadRequest request, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var upload = await db.Uploads.Include(x => x.ImageAsset).Include(x => x.Recipe).SingleOrDefaultAsync(x => x.Id == uploadId && x.OwnerUserId == userId, cancellationToken);
        if (upload is null) return NotFound();
        if (upload.Status is UploadStatus.Uploaded or UploadStatus.Validating or UploadStatus.NeedsReview or UploadStatus.Approved)
            return Ok(await BuildResponseAsync(upload, cancellationToken));
        if (upload.Status != UploadStatus.AwaitingUpload) return Conflict(new { error = $"Upload cannot be completed from state {upload.Status}." });

        var stored = await storage.HeadAsync(upload.ObjectKey, cancellationToken);
        if (stored is null) return BadRequest(new { error = "The R2 object was not found. Upload the file before completing." });
        if (stored.Size != upload.DeclaredSizeBytes) return BadRequest(new { error = "Uploaded object size does not match the declared size." });
        if (!string.IsNullOrWhiteSpace(stored.ContentType) && !string.Equals(stored.ContentType, upload.ContentType, StringComparison.OrdinalIgnoreCase)) return BadRequest(new { error = "Uploaded object content type does not match the declared content type." });
        if (!string.IsNullOrWhiteSpace(upload.DeclaredSha256) && !string.IsNullOrWhiteSpace(request.Sha256) && !string.Equals(upload.DeclaredSha256, request.Sha256, StringComparison.OrdinalIgnoreCase)) return BadRequest(new { error = "Checksum does not match the declared checksum." });

        upload.Status = UploadStatus.Uploaded;
        upload.ActualSizeBytes = stored.Size;
        upload.ETag = stored.ETag;
        upload.UploadedAt = DateTimeOffset.UtcNow;
        upload.CompletedAt = DateTimeOffset.UtcNow;
        upload.ConcurrencyStamp = Guid.NewGuid();
        // Asset identity, recipe link, and the validation job commit with the state change or not at all.
        upload.ImageAsset = await ingestion.RegisterUploadAsync(upload, stored, cancellationToken);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || ex.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        {
            // Lost a race with a concurrent completion (stamp mismatch or the unique ImageAssets.UploadId index); return the winner's state.
            db.ChangeTracker.Clear();
            var current = await db.Uploads.AsNoTracking().Include(x => x.ImageAsset).Include(x => x.Recipe).SingleAsync(x => x.Id == uploadId, cancellationToken);
            return Ok(await BuildResponseAsync(current, cancellationToken));
        }
        logger.LogInformation("Upload {UploadId} completed for user {UserId}; image {ImageId} queued for validation", uploadId, userId, upload.ImageAsset.Id);
        return Ok(await BuildResponseAsync(upload, cancellationToken));
    }

    [HttpGet("{uploadId:guid}")]
    public async Task<ActionResult<UploadResponse>> Get(Guid uploadId, CancellationToken cancellationToken)
    {
        var upload = await db.Uploads.AsNoTracking().Include(x => x.ImageAsset).Include(x => x.Recipe).SingleOrDefaultAsync(x => x.Id == uploadId && x.OwnerUserId == User.GetUserId(), cancellationToken);
        return upload is null ? NotFound() : Ok(await BuildResponseAsync(upload, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyCollection<UploadResponse>>> List(CancellationToken cancellationToken)
    {
        var uploads = await db.Uploads.AsNoTracking().Include(x => x.ImageAsset).Include(x => x.Recipe).Where(x => x.OwnerUserId == User.GetUserId()).OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync(cancellationToken);
        var responses = new List<UploadResponse>(uploads.Count);
        foreach (var upload in uploads) responses.Add(await BuildResponseAsync(upload, cancellationToken));
        return Ok(responses);
    }

    [HttpPost("{uploadId:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid uploadId, CancellationToken cancellationToken)
    {
        var upload = await db.Uploads.SingleOrDefaultAsync(x => x.Id == uploadId && x.OwnerUserId == User.GetUserId(), cancellationToken);
        if (upload is null) return NotFound();
        if (upload.Status is UploadStatus.AwaitingUpload or UploadStatus.Created or UploadStatus.Failed)
        {
            upload.Status = UploadStatus.Cancelled;
            upload.ConcurrencyStamp = Guid.NewGuid();
            await db.SaveChangesAsync(cancellationToken);
        }
        return NoContent();
    }

    private async Task<UploadResponse> BuildResponseAsync(Upload upload, CancellationToken cancellationToken)
    {
        Uri? url = null;
        if (upload.Status is UploadStatus.Uploaded or UploadStatus.Validating or UploadStatus.NeedsReview or UploadStatus.Approved)
            url = await storage.CreateGetUrlAsync(upload.ObjectKey, cancellationToken);
        return ToResponse(upload, url);
    }

    public static UploadResponse ToResponse(Upload upload, Uri? url) => new(upload.Id, upload.Status, upload.ObjectKey, upload.OriginalFileName, upload.ContentType, upload.DeclaredSizeBytes, upload.CreatedAt, upload.UploadedAt, upload.CompletedAt, upload.FailureReason, url, upload.ImageAsset?.Id, NextActionFor(upload.Status), upload.Recipe?.Code);

    private static string? NextActionFor(UploadStatus status) => status switch
    {
        UploadStatus.AwaitingUpload => "presign_and_put",
        UploadStatus.Uploaded or UploadStatus.Validating => "validation",
        UploadStatus.NeedsReview => "admin_review",
        UploadStatus.Approved => "indexing",
        _ => null
    };
}
