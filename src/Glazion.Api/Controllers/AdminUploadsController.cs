using Glazion.Api.Contracts;
using Glazion.Api.Data;
using Glazion.Api.Domain;
using Glazion.Api.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Api.Controllers;

[ApiController]
[Route("api/v1/admin/uploads")]
[Authorize(Roles = "Admin")]
public sealed class AdminUploadsController(GlazionDbContext db, IR2ObjectStorage storage) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyCollection<UploadResponse>>> List([FromQuery] UploadStatus? status, CancellationToken cancellationToken)
    {
        var query = db.Uploads.AsNoTracking().AsQueryable();
        if (status is not null) query = query.Where(x => x.Status == status);
        var uploads = await query.OrderByDescending(x => x.CreatedAt).Take(200).ToListAsync(cancellationToken);
        var result = new List<UploadResponse>(uploads.Count);
        foreach (var upload in uploads)
        {
            Uri? url = null;
            if (upload.Status is UploadStatus.Uploaded or UploadStatus.Validating or UploadStatus.NeedsReview or UploadStatus.Approved)
                url = await storage.CreateGetUrlAsync(upload.ObjectKey, cancellationToken);
            result.Add(new UploadResponse(upload.Id, upload.Status, upload.ObjectKey, upload.OriginalFileName, upload.ContentType, upload.DeclaredSizeBytes, upload.CreatedAt, upload.UploadedAt, upload.CompletedAt, upload.FailureReason, url));
        }
        return Ok(result);
    }

    [HttpPost("{uploadId:guid}/approve")]
    public async Task<IActionResult> Approve(Guid uploadId, CancellationToken cancellationToken)
    {
        var upload = await db.Uploads.SingleOrDefaultAsync(x => x.Id == uploadId, cancellationToken);
        if (upload is null) return NotFound();
        if (upload.Status is not (UploadStatus.Uploaded or UploadStatus.NeedsReview)) return Conflict(new { error = $"Upload cannot be approved from state {upload.Status}." });
        upload.Status = UploadStatus.Approved;
        upload.ConcurrencyStamp = Guid.NewGuid();
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPost("{uploadId:guid}/reject")]
    public async Task<IActionResult> Reject(Guid uploadId, [FromBody] RejectUploadRequest request, CancellationToken cancellationToken)
    {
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
