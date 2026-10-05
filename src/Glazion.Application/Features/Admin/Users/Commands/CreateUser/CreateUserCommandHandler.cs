using Glazion.Application.Common.Interfaces;
using Glazion.Application.Features.Admin.Users.DTOs;
using Glazion.Domain.Common;
using Glazion.Domain.Entities;
using Glazion.Domain.Errors;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Features.Admin.Users.Commands.CreateUser;

public sealed class CreateUserCommandHandler(
    IGlazionDbContext db,
    IPasswordService passwordService)
    : IRequestHandler<CreateUserCommand, Result<UserDto>>
{
    public async Task<Result<UserDto>> Handle(CreateUserCommand request, CancellationToken cancellationToken)
    {
        var username = request.Username.Trim();
        var exists = await db.Users.AnyAsync(u => u.Username == username, cancellationToken);
        if (exists)
            return Result.Failure<UserDto>(DomainErrors.User.UsernameConflict);

        var hash = passwordService.Hash(request.Password);
        var user = AppUser.Create(username, request.DisplayName, hash);

        db.Users.Add(user);
        db.AuditEvents.Add(AuditEvent.Create("AppUser", user.Id, null, "Created"));
        await db.SaveChangesAsync(cancellationToken);

        return Result.Success(ToDto(user));
    }

    private static UserDto ToDto(AppUser u) =>
        new(u.Id, u.Username, u.DisplayName, u.Role, u.AccountStatus, u.CreatedAt, u.UpdatedAt);
}
