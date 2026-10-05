using Glazion.Application.Common.Interfaces;
using Glazion.Application.Features.Auth.DTOs;
using Glazion.Domain.Common;
using Glazion.Domain.Errors;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Features.Auth.Queries.GetCurrentUser;

public sealed class GetCurrentUserQueryHandler(IGlazionDbContext db)
    : IRequestHandler<GetCurrentUserQuery, Result<CurrentUserDto>>
{
    public async Task<Result<CurrentUserDto>> Handle(GetCurrentUserQuery request, CancellationToken cancellationToken)
    {
        var user = await db.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);

        if (user is null)
            return Result.Failure<CurrentUserDto>(DomainErrors.User.NotFound);

        return Result.Success(new CurrentUserDto(
            user.Id,
            user.Username,
            user.DisplayName,
            user.Role,
            user.AccountStatus,
            user.CreatedAt));
    }
}
