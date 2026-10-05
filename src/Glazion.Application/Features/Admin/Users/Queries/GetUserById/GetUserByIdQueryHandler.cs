using Glazion.Application.Common.Interfaces;
using Glazion.Application.Features.Admin.Users.DTOs;
using Glazion.Domain.Common;
using Glazion.Domain.Errors;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Features.Admin.Users.Queries.GetUserById;

public sealed class GetUserByIdQueryHandler(IGlazionDbContext db)
    : IRequestHandler<GetUserByIdQuery, Result<UserDto>>
{
    public async Task<Result<UserDto>> Handle(GetUserByIdQuery request, CancellationToken cancellationToken)
    {
        var u = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.UserId, cancellationToken);
        if (u is null) return Result.Failure<UserDto>(DomainErrors.User.NotFound);
        return Result.Success(new UserDto(u.Id, u.Username, u.DisplayName, u.Role, u.AccountStatus, u.CreatedAt, u.UpdatedAt));
    }
}
