using Glazion.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Features.Auth.Commands.Logout;

public sealed class LogoutCommandHandler(IGlazionDbContext db) : IRequestHandler<LogoutCommand>
{
    public async Task Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        var sessions = await db.RefreshTokens
            .Where(s => s.UserId == request.UserId && s.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var session in sessions)
            session.Revoke();

        await db.SaveChangesAsync(cancellationToken);
    }
}
