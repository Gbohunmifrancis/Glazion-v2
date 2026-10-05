using Glazion.Application.Common;
using Glazion.Application.Common.Interfaces;
using Glazion.Application.Features.Admin.Users.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Features.Admin.Users.Queries.GetUsers;

public sealed class GetUsersQueryHandler(IGlazionDbContext db)
    : IRequestHandler<GetUsersQuery, PagedResult<UserDto>>
{
    public async Task<PagedResult<UserDto>> Handle(GetUsersQuery request, CancellationToken cancellationToken)
    {
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var query = db.Users.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.Cursor))
            query = query.Where(u => u.Username.CompareTo(request.Cursor) > 0);

        query = query.OrderBy(u => u.Username);

        var total = await db.Users.CountAsync(cancellationToken);
        var items = await query.Take(pageSize + 1).ToListAsync(cancellationToken);

        string? nextCursor = null;
        if (items.Count > pageSize)
        {
            nextCursor = items[pageSize - 1].Username;
            items = items.Take(pageSize).ToList();
        }

        return new PagedResult<UserDto>(
            items.Select(u => new UserDto(u.Id, u.Username, u.DisplayName, u.Role, u.AccountStatus, u.CreatedAt, u.UpdatedAt)).ToList(),
            total,
            nextCursor);
    }
}
