using Glazion.Application.Common;
using Glazion.Application.Common.Interfaces;
using Glazion.Application.Features.Admin.CaptureCodes.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Features.Admin.CaptureCodes.Queries.GetCaptureCodes;

public sealed class GetCaptureCodesQueryHandler(IGlazionDbContext db)
    : IRequestHandler<GetCaptureCodesQuery, PagedResult<CaptureCodeDto>>
{
    public async Task<PagedResult<CaptureCodeDto>> Handle(GetCaptureCodesQuery request, CancellationToken cancellationToken)
    {
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var query = db.CaptureCodes.AsNoTracking()
            .Include(c => c.AssignedUser)
            .AsQueryable();

        if (request.AssignedUserId.HasValue)
            query = query.Where(c => c.AssignedUserId == request.AssignedUserId.Value);

        if (request.ActiveOnly == true)
            query = query.Where(c => c.IsActive && (c.ExpiresAt == null || c.ExpiresAt > DateTimeOffset.UtcNow));

        var total = await query.CountAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(request.Cursor) && DateTimeOffset.TryParse(request.Cursor, out var cursorDate))
            query = query.Where(c => c.CreatedAt < cursorDate);
            
        query = query.OrderByDescending(c => c.CreatedAt);

        var items = await query.Take(pageSize + 1).ToListAsync(cancellationToken);

        string? nextCursor = null;
        if (items.Count > pageSize)
        {
            nextCursor = items[pageSize - 1].CreatedAt.ToString("O");
            items = items.Take(pageSize).ToList();
        }

        var codeIds = items.Select(c => c.Id).ToList();
        var recipeCounts = await db.CodeRecipes.AsNoTracking()
            .Where(cr => codeIds.Contains(cr.CaptureCodeId))
            .GroupBy(cr => cr.CaptureCodeId)
            .Select(g => new { CaptureCodeId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CaptureCodeId, x => x.Count, cancellationToken);

        return new PagedResult<CaptureCodeDto>(
            items.Select(c => new CaptureCodeDto(
                c.Id, null, c.MaskedSuffix, c.AssignedUserId,
                c.AssignedUser.Username, c.LabelPrefix,
                c.IsActive, c.CreatedAt, c.ExpiresAt, c.RevokedAt,
                recipeCounts.GetValueOrDefault(c.Id))).ToList(),
            total,
            nextCursor);
    }
}
