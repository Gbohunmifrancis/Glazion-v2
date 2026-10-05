using Glazion.Application.Common.Interfaces;
using Glazion.Application.Features.Auth.DTOs;
using Glazion.Domain.Common;
using Glazion.Domain.Entities;
using Glazion.Domain.Errors;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Glazion.Application.Features.Auth.Commands.Login;

public sealed class JwtOptions
{
    public string Secret { get; set; } = string.Empty;
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public int AccessTokenExpirationMinutes { get; set; } = 60;
    public int RefreshTokenExpirationDays { get; set; } = 30;
}

public sealed class LoginCommandHandler(
    IGlazionDbContext db,
    IPasswordService passwordService,
    ITokenService tokenService,
    IOptions<JwtOptions> jwtOptions)
    : IRequestHandler<LoginCommand, Result<LoginResult>>
{
    public async Task<Result<LoginResult>> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var user = await db.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Username == request.Username.Trim(), cancellationToken);

        if (user is null || !passwordService.Verify(request.Password, user.PasswordHash))
            return Result.Failure<LoginResult>(DomainErrors.User.InvalidCredentials);

        if (!user.IsActive)
            return Result.Failure<LoginResult>(DomainErrors.User.NotActive);

        var accessToken = tokenService.CreateAccessToken(user);
        var rawRefreshToken = tokenService.CreateRefreshToken();
        var refreshTokenHash = tokenService.HashToken(rawRefreshToken);
        
        var options = jwtOptions.Value;
        var expiresAt = DateTimeOffset.UtcNow.AddDays(options.RefreshTokenExpirationDays);

        var session = RefreshToken.Create(user.Id, refreshTokenHash, expiresAt);
        db.RefreshTokens.Add(session);
        await db.SaveChangesAsync(cancellationToken);

        var tokens = new AuthTokensResult(
            accessToken,
            rawRefreshToken,
            options.AccessTokenExpirationMinutes * 60);

        return Result.Success(new LoginResult(
            tokens,
            user.Id,
            user.Username,
            user.DisplayName,
            user.Role,
            user.AccountStatus));
    }
}
