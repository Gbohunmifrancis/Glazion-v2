using Glazion.Api.Contracts;
using Glazion.Api.Data;
using Glazion.Api.Domain;
using Glazion.Api.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Api.Controllers;

[ApiController]
[Route("api/v1/admin/uploads")]
[Authorize(Roles = "Admin")]
public sealed class AdminUploadsController(GlazionDbContext db, IR2ObjectStorage storage, IImageIngestionService ingestion, ILogger<AdminUploadsController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyCollection<UploadResponse>>> List([FromQuery] UploadStatus? status, CancellationToken cancellationToken)
    {
        var query = db.Uploads.AsNoTracking().Include(x => x.ImageAsset).AsQueryable();
        if (status is not null) query = query.Where(x => x.Status == status);
        var uploads = await query.OrderByDescending(x => x.CreatedAt).Take(200).ToListAsync(cancellationToken);
        var result = new List<UploadResponse>(uploads.Count);
        foreach (var upload in uploads)
        {
            Uri? url = null;
            if (upload.Status is UploadStatus.Uploaded or UploadStatus.Validating or UploadStatus.NeedsReview or UploadStatus.Approved)
                url = await storage.CreateGetUrlAsync(upload.ObjectKey, cancellationToken);
            result.Add(UploadsController.ToResponse(upload, url));
        }
        return Ok(result);
    }

    /// <summary>
    /// Approval requires the worker to have inspected the object (QualityStatus Passed or NeedsReview). It can attach
    /// the recipe the curator confirms, bumps SourceVersion, and is the hand-off point to indexing.
    /// </summary>
    [HttpPost("{uploadId:guid}/approve")]
    public async Task<IActionResult> Approve(Guid uploadId, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ApproveUploadRequest? request, CancellationToken cancellationToken)
    {
        var upload = await db.Uploads.Include(x => x.ImageAsset).SingleOrDefaultAsync(x => x.Id == uploadId, cancellationToken);
        if (upload is null) return NotFound();
        if (upload.Status == UploadStatus.Approved) return NoContent();
        if (upload.Status is not (UploadStatus.Uploaded or UploadStatus.Validating or UploadStatus.NeedsReview)) return Conflict(new { error = $"Upload cannot be approved from state {upload.Status}." });
        var asset = upload.ImageAsset;
        if (asset is null || asset.QualityStatus == QualityStatus.Pending) return Conflict(new { error = "Image validation has not completed yet. Approve after the validation job finishes." });
        if (asset.QualityStatus == QualityStatus.Failed) return Conflict(new { error = "Image failed validation and cannot be approved.", reasons = asset.QualityReasonsJson });

        var adminId = User.GetUserId();
        if (request?.RecipeId is { } recipeId)
        {
            try { await ingestion.AttachRecipeAsync(asset, recipeId, adminId, verified: true, cancellationToken); }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        }
        upload.Status = UploadStatus.Approved;
        upload.ConcurrencyStamp = Guid.NewGuid();
        asset.ApprovalStatus = ApprovalStatus.Approved;
        asset.ApprovedAt = DateTimeOffset.UtcNow;
        asset.ApprovedBy = adminId;
        asset.SourceVersion++;
        asset.UpdatedAt = DateTimeOffset.UtcNow;
        asset.ConcurrencyStamp = Guid.NewGuid();
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Upload {UploadId} / image {ImageId} approved by {AdminId} (sourceVersion {SourceVersion})", upload.Id, asset.Id, adminId, asset.SourceVersion);
        return NoContent();
    }

    [HttpPost("{uploadId:guid}/reject")]
    public async Task<IActionResult> Reject(Guid uploadId, [FromBody] RejectUploadRequest request, CancellationToken cancellationToken)
    {
        var upload = await db.Uploads.Include(x => x.ImageAsset).SingleOrDefaultAsync(x => x.Id == uploadId, cancellationToken);
        if (upload is null) return NotFound();
        if (upload.Status is UploadStatus.Approved or UploadStatus.Cancelled) return Conflict(new { error = $"Upload cannot be rejected from state {upload.Status}." });
        upload.Status = UploadStatus.Rejected;
        upload.FailureReason = string.IsNullOrWhiteSpace(request.Reason) ? "Rejected by admin." : request.Reason.Trim();
        upload.ConcurrencyStamp = Guid.NewGuid();
        if (upload.ImageAsset is { } asset)
        {
            asset.ApprovalStatus = ApprovalStatus.Rejected;
            asset.SourceVersion++;
            asset.UpdatedAt = DateTimeOffset.UtcNow;
            asset.ConcurrencyStamp = Guid.NewGuid();
        }
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}

public sealed record RejectUploadRequest(string? Reason);
