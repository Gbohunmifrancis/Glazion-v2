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
public sealed class AdminUploadsController(GlazionDbContext db, IR2ObjectStorage storage, ImageApprovalService approvals) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyCollection<UploadResponse>>> List([FromQuery] UploadStatus? status, CancellationToken cancellationToken)
    {
        var query = db.Uploads.AsNoTracking().Include(x => x.ImageAsset).Include(x => x.Recipe).AsQueryable();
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

    /// <summary>Approval requires the worker to have inspected the object; it may attach the recipe the curator confirms and queues indexing.</summary>
    [HttpPost("{uploadId:guid}/approve")]
    public async Task<IActionResult> Approve(Guid uploadId, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ApproveUploadRequest? request, CancellationToken cancellationToken)
    {
        var upload = await db.Uploads.AsNoTracking().SingleOrDefaultAsync(x => x.Id == uploadId, cancellationToken);
        if (upload is null) return NotFound();
        var asset = await ImageApprovalService.ForApproval(db).SingleOrDefaultAsync(x => x.UploadId == uploadId, cancellationToken);
        if (asset is null) return Conflict(new { error = upload.Status == UploadStatus.AwaitingUpload ? "Upload has not been completed." : "Image validation has not completed yet. Approve after the validation job finishes." });
        var outcome = await approvals.ApproveAsync(asset, User.GetUserId(), request?.RecipeId, cancellationToken);
        return outcome.Succeeded ? NoContent() : StatusCode(outcome.StatusCode, new { error = outcome.Error });
    }

    [HttpPost("{uploadId:guid}/reject")]
    public async Task<IActionResult> Reject(Guid uploadId, [FromBody] RejectUploadRequest request, CancellationToken cancellationToken)
    {
        var asset = await ImageApprovalService.ForApproval(db).SingleOrDefaultAsync(x => x.UploadId == uploadId, cancellationToken);
        if (asset is not null)
        {
            var outcome = await approvals.RejectAsync(asset, User.GetUserId(), request.Reason, cancellationToken);
            return outcome.Succeeded ? NoContent() : StatusCode(outcome.StatusCode, new { error = outcome.Error });
        }
        // No asset yet (never completed): reject the bare upload row.
        var upload = await db.Uploads.SingleOrDefaultAsync(x => x.Id == uploadId, cancellationToken);
        if (upload is null) return NotFound();
        if (upload.Status is UploadStatus.Approved or UploadStatus.Cancelled) return Conflict(new { error = $"Upload cannot be rejected from state {upload.Status}." });
        upload.Status = UploadStatus.Rejected;
        upload.FailureReason = string.IsNullOrWhiteSpace(request.Reason) ? "Rejected by admin." : request.Reason.Trim();
        upload.ConcurrencyStamp = Guid.NewGuid();
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}

public sealed record RejectUploadRequest(string? Reason);
