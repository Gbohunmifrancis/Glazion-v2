using Glazion.Application.Features.Admin.Users.DTOs;
using Glazion.Domain.Common;
using MediatR;

namespace Glazion.Application.Features.Admin.Users.Commands.CreateUser;

public sealed record CreateUserCommand(
    string Username,
    string Password,
    string DisplayName) : IRequest<Result<UserDto>>;
