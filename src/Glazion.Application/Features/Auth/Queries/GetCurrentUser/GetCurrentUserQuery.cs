using Glazion.Application.Features.Auth.DTOs;
using Glazion.Domain.Common;
using MediatR;

namespace Glazion.Application.Features.Auth.Queries.GetCurrentUser;

public sealed record GetCurrentUserQuery(Guid UserId) : IRequest<Result<CurrentUserDto>>;
