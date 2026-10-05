using Glazion.Application.Common.Interfaces;
using Glazion.Application.Features.Auth.Commands.Login;
using Glazion.Application.Features.Auth.DTOs;
using Glazion.Domain.Common;
using Glazion.Domain.Entities;
using Glazion.Domain.Errors;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Glazion.Application.Features.Auth.Commands.Refresh;

public sealed class RefreshCommandHandler(
    IGlazionDbContext db,
    ITokenService tokenService,
    IOptions<JwtOptions> jwtOptions)
    : IRequestHandler<RefreshCommand, Result<AuthTokensResult>>
{
    public async Task<Result<AuthTokensResult>> Handle(RefreshCommand request, CancellationToken cancellationToken)
    {
        var tokenHash = tokenService.HashToken(request.RefreshToken);

        var session = await db.RefreshTokens
            .Include(r => r.User)
            .SingleOrDefaultAsync(r => r.TokenHash == tokenHash, cancellationToken);

        if (session is null || !session.IsValid || !session.User.IsActive)
            return Result.Failure<AuthTokensResult>(DomainErrors.User.InvalidCredentials);

        // Revoke old token
        session.Revoke();

        // Generate new tokens
        var options = jwtOptions.Value;
        var newAccessToken = tokenService.CreateAccessToken(session.User);
        var newRawRefreshToken = tokenService.CreateRefreshToken();
        var newRefreshTokenHash = tokenService.HashToken(newRawRefreshToken);
        var newExpiresAt = DateTimeOffset.UtcNow.AddDays(options.RefreshTokenExpirationDays);

        var newSession = RefreshToken.Create(session.UserId, newRefreshTokenHash, newExpiresAt);
        db.RefreshTokens.Add(newSession);
        
        await db.SaveChangesAsync(cancellationToken);

        return Result.Success(new AuthTokensResult(
            newAccessToken,
            newRawRefreshToken,
            options.AccessTokenExpirationMinutes * 60));
    }
}
