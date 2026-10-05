using Glazion.Application.Common.Interfaces;
using Glazion.Domain.Common;
using Glazion.Domain.Entities;
using Glazion.Domain.Errors;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Features.Admin.Users.Commands.SetUserStatus;

public sealed class SetUserStatusCommandHandler(IGlazionDbContext db)
    : IRequestHandler<SetUserStatusCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(SetUserStatusCommand request, CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
        if (user is null)
            return Result.Failure<bool>(DomainErrors.User.NotFound);

        var oldStatus = user.AccountStatus.ToString();
        user.SetStatus(request.NewStatus);

        db.AuditEvents.Add(AuditEvent.Create(
            "AppUser", user.Id, request.ActorId, "StatusChanged",
            oldValueJson: $"{{\"status\":\"{oldStatus}\"}}",
            newValueJson: $"{{\"status\":\"{request.NewStatus}\"}}")
        );

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success(true);
    }
}
