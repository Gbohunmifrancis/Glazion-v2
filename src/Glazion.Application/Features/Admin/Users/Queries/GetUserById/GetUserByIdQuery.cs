using Glazion.Application.Features.Admin.Users.DTOs;
using Glazion.Domain.Common;
using MediatR;

namespace Glazion.Application.Features.Admin.Users.Queries.GetUserById;

public sealed record GetUserByIdQuery(Guid UserId) : IRequest<Result<UserDto>>;
