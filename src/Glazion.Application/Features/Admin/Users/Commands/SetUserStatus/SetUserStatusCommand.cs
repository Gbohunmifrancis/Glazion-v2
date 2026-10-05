using Glazion.Domain.Common;
using Glazion.Domain.Enums;
using MediatR;

namespace Glazion.Application.Features.Admin.Users.Commands.SetUserStatus;

public sealed record SetUserStatusCommand(
    Guid UserId,
    AccountStatus NewStatus,
    Guid ActorId) : IRequest<Result<bool>>;
