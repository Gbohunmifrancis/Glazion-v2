using Glazion.Domain.Enums;

namespace Glazion.Application.Features.Admin.Users.DTOs;

public sealed record UserDto(
    Guid Id,
    string Username,
    string DisplayName,
    UserRole Role,
    AccountStatus AccountStatus,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
