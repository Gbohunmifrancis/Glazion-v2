using Glazion.Api.Common;
using Glazion.Application.Common.Interfaces;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Glazion.Domain.Enums;

namespace Glazion.Api.Controllers.V2.Admin;

[Route("api/v2/admin")]
[Authorize(Roles = "Admin")]
public sealed class AdminOverviewController(IGlazionDbContext db) : ApiControllerBase
{
    public sealed record OverviewDto(
        int TotalUsers,
        int ActiveCaptureCodes,
        int ActiveRecipes,
        int TotalUploads,
        int PendingReview);

    [HttpGet("overview")]
    public async Task<ActionResult<OverviewDto>> Overview(CancellationToken cancellationToken)
    {
        var totalUsers = await db.Users.CountAsync(cancellationToken);
        var activeCodes = await db.CaptureCodes.CountAsync(
            c => c.IsActive && (c.ExpiresAt == null || c.ExpiresAt > DateTimeOffset.UtcNow),
            cancellationToken);
        var activeRecipes = await db.Recipes.CountAsync(r => r.IsActive, cancellationToken);
        var totalUploads = await db.Uploads.CountAsync(cancellationToken);
        var pendingReview = await db.Uploads.CountAsync(
            u => u.Status == UploadStatus.Uploaded || u.Status == UploadStatus.NeedsReview,
            cancellationToken);

        return Ok(new OverviewDto(totalUsers, activeCodes, activeRecipes, totalUploads, pendingReview));
    }
}
