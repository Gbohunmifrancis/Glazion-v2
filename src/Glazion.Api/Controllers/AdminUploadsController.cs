using Glazion.Api.Email;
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
[Route("api/v2/admin/uploads")]
[Authorize(Roles = "Admin")]
public sealed class AdminUploadsController(GlazionDbContext db, IR2ObjectStorage storage, ImageApprovalService approvals) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<AdminUploadDto>> List([FromQuery] string? cursor, [FromQuery] int? pageSize, [FromQuery] UploadStatus? status, [FromQuery] Guid? ownerUserId, CancellationToken cancellationToken)
    {
        var query = db.Uploads.AsNoTracking().Include(x => x.ImageAsset).Include(x => x.Recipe).Include(x => x.OwnerUser).Include(x => x.TileTask).ThenInclude(x => x!.AssignedUser).AsSplitQuery().AsQueryable();
        if (status is not null) query = query.Where(x => x.Status == status);
        if (ownerUserId is not null) query = query.Where(x => x.OwnerUserId == ownerUserId);
        return Paging.PageAsync(query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id), cursor, pageSize, async rows =>
        {
            var result = new List<AdminUploadDto>(rows.Count);
            foreach (var u in rows)
            {
                var visible = UploadContentTypes.HasObject(u.Status);
                var url = visible ? await storage.CreateGetUrlAsync(u.ObjectKey, cancellationToken) : null;
                var thumbnail = visible ? await UploadContentTypes.ThumbnailUrlAsync(u, storage, cancellationToken) : null;
                var back = visible ? await UploadContentTypes.BackUrlAsync(u, storage, cancellationToken) : null;
                result.Add(new AdminUploadDto(u.Id, u.OwnerUserId, u.OwnerUser?.Username, u.CaptureCodeId, u.Status, u.ObjectKey, u.OriginalFileName, u.ContentType,
                    u.DeclaredSizeBytes, u.ActualSizeBytes, u.FailureReason, u.ReviewNote, u.CreatedAt, u.UploadedAt, u.ReviewedAt, url,
                    u.RecipeId, u.Recipe?.Name, u.Recipe?.Code, u.ImageAsset?.Id, u.ImageAsset?.QualityStatus, thumbnail, u.ImageAsset?.ClayBody ?? u.ClayBody, back, u.TileTask?.AssignedUser?.Username,
                    u.ImageAsset?.ClayBodies() ?? UploadClayBodies(u), u.SetId, u.ImageAsset?.GlazeDefect ?? u.GlazeDefect));
            }
            return (IReadOnlyList<AdminUploadDto>)result;
        }, cancellationToken);
    }

    /// <summary>
    /// Approval requires the worker to have inspected the object; it may attach the recipe the curator confirms and queues indexing.
    /// A photo of a set (the tiles together, the single tile front and back) is approved with the set's other photos
    /// waiting for review or rejected ("approve instead" changes the set's decision); one still being checked holds the
    /// set back. A photo not sent yet is left for later.
    /// </summary>
    [HttpPost("{uploadId:guid}/approve")]
    public async Task<IActionResult> Approve(Guid uploadId, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ApproveUploadRequest? request, CancellationToken cancellationToken)
    {
        var upload = await db.Uploads.AsNoTracking().SingleOrDefaultAsync(x => x.Id == uploadId, cancellationToken) ?? throw ApiProblems.NotFound("Upload");
        var asset = await ImageApprovalService.ForApproval(db).SingleOrDefaultAsync(x => x.UploadId == uploadId, cancellationToken);
        if (asset is null)
            throw ApiProblems.Conflict("not_ready_for_review", upload.Status == UploadStatus.AwaitingUpload ? "This upload has not been completed yet." : "The photo is still being checked. Approve it once validation has finished.");
        var others = await OthersInSetAsync(upload, [UploadStatus.Uploaded, UploadStatus.Validating, UploadStatus.NeedsReview, UploadStatus.Rejected], cancellationToken);
        if (others.Any(x => x.Status is UploadStatus.Uploaded or UploadStatus.Validating))
            throw ApiProblems.Conflict("not_ready_for_review", "Another photo of this set is still being checked. Approve the set once it has finished.");
        var outcome = await approvals.ApproveAsync(asset, User.GetUserId(), request?.RecipeId, request?.Note, cancellationToken);
        if (!outcome.Succeeded) throw outcome.ToProblem();
        foreach (var other in others)
        {
            var otherAsset = await ImageApprovalService.ForApproval(db).SingleOrDefaultAsync(x => x.UploadId == other.Id, cancellationToken);
            if (otherAsset is null || otherAsset.QualityStatus == QualityStatus.Failed) continue;
            var next = await approvals.ApproveAsync(otherAsset, User.GetUserId(), request?.RecipeId, null, cancellationToken);
            if (!next.Succeeded) throw next.ToProblem();
        }
        return NoContent();
    }

    /// <summary>
    /// Corrects the glaze defect of a photo, and of the other photos of its set: the defect belongs to the tiles, so
    /// the set says one thing. The image's record changes with it; search shows it from the next search on.
    /// </summary>
    [HttpPut("{uploadId:guid}/glaze-defect")]
    public async Task<IActionResult> SetGlazeDefect(Guid uploadId, SetGlazeDefectRequest request, CancellationToken cancellationToken)
    {
        if (!GlazeDefects.TryNormalize(request.GlazeDefect, out var defect) || defect is null)
            throw ApiProblems.Validation("glazeDefect", $"Glaze defect must be one of {GlazeDefects.Choices}.");
        var upload = await db.Uploads.AsNoTracking().SingleOrDefaultAsync(x => x.Id == uploadId, cancellationToken) ?? throw ApiProblems.NotFound("Upload");
        var ids = upload.SetId is { } setId
            ? await db.Uploads.Where(x => x.SetId == setId && x.Status != UploadStatus.Cancelled).Select(x => x.Id).ToListAsync(cancellationToken)
            : [upload.Id];
        var now = DateTimeOffset.UtcNow;
        foreach (var u in await db.Uploads.Where(x => ids.Contains(x.Id)).ToListAsync(cancellationToken))
        {
            u.GlazeDefect = defect;
            u.ConcurrencyStamp = Guid.NewGuid();
        }
        foreach (var a in await db.ImageAssets.Where(x => x.UploadId != null && ids.Contains(x.UploadId.Value)).ToListAsync(cancellationToken))
        {
            a.GlazeDefect = defect;
            a.UpdatedAt = now;
            a.ConcurrencyStamp = Guid.NewGuid();
        }
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    /// <summary>The set's other uploads in these states (none for a photo taken on its own).</summary>
    private async Task<List<Upload>> OthersInSetAsync(Upload upload, UploadStatus[] states, CancellationToken cancellationToken) =>
        upload.SetId is { } setId
            ? await db.Uploads.AsNoTracking().Where(x => x.SetId == setId && x.Id != upload.Id && states.Contains(x.Status)).ToListAsync(cancellationToken)
            : [];

    /// <summary>
    /// Rejecting a photo of a set rejects the set's other photos, waiting or approved ("reject instead" changes the
    /// set's decision and takes it out of search), so the set is taken again as one.
    /// </summary>
    [HttpPost("{uploadId:guid}/reject")]
    public async Task<IActionResult> Reject(Guid uploadId, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RejectUploadRequest? request, CancellationToken cancellationToken)
    {
        var first = await db.Uploads.AsNoTracking().SingleOrDefaultAsync(x => x.Id == uploadId, cancellationToken) ?? throw ApiProblems.NotFound("Upload");
        var waiting = await OthersInSetAsync(first, [UploadStatus.AwaitingUpload, UploadStatus.Uploaded, UploadStatus.Validating, UploadStatus.NeedsReview,
            UploadStatus.Approved, UploadStatus.Indexing, UploadStatus.Indexed], cancellationToken);
        await RejectOneAsync(uploadId, request, notify: true, cancellationToken);
        foreach (var other in waiting) await RejectOneAsync(other.Id, request, notify: false, cancellationToken);
        return NoContent();
    }

    private async Task RejectOneAsync(Guid uploadId, RejectUploadRequest? request, bool notify, CancellationToken cancellationToken)
    {
        var asset = await ImageApprovalService.ForApproval(db).SingleOrDefaultAsync(x => x.UploadId == uploadId, cancellationToken);
        if (asset is not null)
        {
            var outcome = await approvals.RejectAsync(asset, User.GetUserId(), request?.Reason, cancellationToken);
            if (!outcome.Succeeded) throw outcome.ToProblem();
            if (notify && this.Notify() is { } notifier) await notifier.SafelyAsync(() => notifier.PhotoRejectedAsync(uploadId, cancellationToken));
            return;
        }
        // No asset yet (never completed): reject the bare upload row.
        var upload = await db.Uploads.SingleOrDefaultAsync(x => x.Id == uploadId, cancellationToken) ?? throw ApiProblems.NotFound("Upload");
        if (upload.Status is UploadStatus.Rejected) return;
        if (upload.Status is UploadStatus.Approved or UploadStatus.Indexing or UploadStatus.Indexed or UploadStatus.Cancelled)
            throw ApiProblems.Conflict("invalid_upload_state", $"This upload is {upload.Status} and cannot be rejected.");
        upload.Status = UploadStatus.Rejected;
        upload.ReviewNote = ImageApprovalService.RejectionNote(request?.Reason);
        upload.ReviewedAt = DateTimeOffset.UtcNow;
        upload.ReviewedBy = User.GetUserId();
        upload.ConcurrencyStamp = Guid.NewGuid();
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Every clay body in an upload's photo: its own, then the tiles taken with it.</summary>
    internal static IReadOnlyList<string> UploadClayBodies(Upload u) =>
        u.ClayBody is null ? u.ExtraClayBodies : [u.ClayBody, .. u.ExtraClayBodies.Where(c => c != u.ClayBody)];
}
