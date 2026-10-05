using Glazion.Application.Common;
using Glazion.Application.Common.Interfaces;
using Glazion.Application.Features.Uploads.Commands.CreateUpload;
using Glazion.Application.Features.Uploads.DTOs;
using Glazion.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Features.Uploads.Queries.GetMyUploads;

public sealed class GetMyUploadsQueryHandler(IGlazionDbContext db, IR2ObjectStorage storage)
    : IRequestHandler<GetMyUploadsQuery, PagedResult<UploadDto>>
{
    public async Task<PagedResult<UploadDto>> Handle(GetMyUploadsQuery request, CancellationToken cancellationToken)
    {
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var query = db.Uploads.AsNoTracking().Include(u => u.Recipe).Where(u => u.OwnerUserId == request.OwnerUserId);
        var total = await query.CountAsync(cancellationToken);
        
        if (!string.IsNullOrWhiteSpace(request.Cursor) && DateTimeOffset.TryParse(request.Cursor, out var cursorDate))
            query = query.Where(u => u.CreatedAt < cursorDate);
            
        query = query.OrderByDescending(u => u.CreatedAt);

        var items = await query.Take(pageSize + 1).ToListAsync(cancellationToken);
        string? nextCursor = null;
        if (items.Count > pageSize) { nextCursor = items[pageSize - 1].CreatedAt.ToString("O"); items = items.Take(pageSize).ToList(); }

        var results = new List<UploadDto>(items.Count);
        foreach (var u in items)
        {
            Uri? url = null;
            if (u.Status is UploadStatus.Uploaded or UploadStatus.Validating
                or UploadStatus.NeedsReview or UploadStatus.Approved or UploadStatus.Indexing or UploadStatus.Indexed)
                url = await storage.CreateGetUrlAsync(u.ObjectKey, cancellationToken);
            results.Add(CreateUploadCommandHandler.ToDto(u, url));
        }

        return new PagedResult<UploadDto>(results, total, nextCursor);
    }
}
