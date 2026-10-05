using Glazion.Application.Common;
using Glazion.Application.Common.Interfaces;
using Glazion.Application.Features.Admin.Uploads.DTOs;
using Glazion.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Features.Admin.Uploads.Queries.GetAdminUploads;

public sealed class GetAdminUploadsQueryHandler(IGlazionDbContext db, IR2ObjectStorage storage)
    : IRequestHandler<GetAdminUploadsQuery, PagedResult<AdminUploadDto>>
{
    public async Task<PagedResult<AdminUploadDto>> Handle(GetAdminUploadsQuery request, CancellationToken cancellationToken)
    {
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var query = db.Uploads.AsNoTracking().Include(u => u.OwnerUser).Include(u => u.Recipe).AsQueryable();

        if (request.StatusFilter.HasValue)
            query = query.Where(u => u.Status == request.StatusFilter.Value);
        if (request.OwnerUserIdFilter.HasValue)
            query = query.Where(u => u.OwnerUserId == request.OwnerUserIdFilter.Value);

        var total = await query.CountAsync(cancellationToken);
        
        if (!string.IsNullOrWhiteSpace(request.Cursor) && DateTimeOffset.TryParse(request.Cursor, out var cursorDate))
            query = query.Where(u => u.CreatedAt < cursorDate);
            
        query = query.OrderByDescending(u => u.CreatedAt);

        var items = await query.Take(pageSize + 1).ToListAsync(cancellationToken);
        string? nextCursor = null;
        if (items.Count > pageSize) { nextCursor = items[pageSize - 1].CreatedAt.ToString("O"); items = items.Take(pageSize).ToList(); }

        var results = new List<AdminUploadDto>(items.Count);
        foreach (var u in items)
        {
            Uri? url = null;
            if (u.Status is UploadStatus.Uploaded or UploadStatus.Validating
                or UploadStatus.NeedsReview or UploadStatus.Approved or UploadStatus.Indexing or UploadStatus.Indexed)
                url = await storage.CreateGetUrlAsync(u.ObjectKey, cancellationToken);

            results.Add(new AdminUploadDto(
                u.Id, u.OwnerUserId, u.OwnerUser.Username, u.CaptureCodeId,
                u.Status, u.ObjectKey, u.OriginalFileName, u.ContentType,
                u.DeclaredSizeBytes, u.ActualSizeBytes, u.FailureReason, u.ReviewNote,
                u.CreatedAt, u.UploadedAt, u.ReviewedAt, url,
                u.RecipeId, u.Recipe?.Name));
        }

        return new PagedResult<AdminUploadDto>(results, total, nextCursor);
    }
}
