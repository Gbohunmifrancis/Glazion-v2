using Glazion.Domain.Enums;

namespace Glazion.Application.Features.Auth.DTOs;

public sealed record LoginRequest(string Username, string Password);

public sealed record AuthTokensResult(
    string AccessToken,
    string RefreshToken,
    int ExpiresInSeconds);

public sealed record LoginResult(
    AuthTokensResult Tokens,
    Guid UserId,
    string Username,
    string DisplayName,
    UserRole Role,
    AccountStatus AccountStatus);

public sealed record RefreshRequest(string RefreshToken);

public sealed record CurrentUserDto(
    Guid Id,
    string Username,
    string DisplayName,
    UserRole Role,
    AccountStatus AccountStatus,
    DateTimeOffset CreatedAt);
