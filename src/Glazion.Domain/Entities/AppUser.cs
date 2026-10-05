using Glazion.Domain.Enums;

namespace Glazion.Domain.Entities;

public sealed class AppUser
{
    public Guid Id { get; private set; }
    public string Username { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public string? Email { get; private set; }
    public UserRole Role { get; private set; }
    public AccountStatus AccountStatus { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    // Navigation
    public IReadOnlyCollection<CaptureCode> AssignedCodes { get; private set; } = new List<CaptureCode>();
    public IReadOnlyCollection<Upload> Uploads { get; private set; } = new List<Upload>();

    private AppUser() { } // EF Core constructor

    public static AppUser Create(
        string username,
        string displayName,
        string passwordHash,
        UserRole role = UserRole.User,
        string? email = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        return new AppUser
        {
            Id = Guid.NewGuid(),
            Username = username.Trim(),
            DisplayName = displayName.Trim(),
            PasswordHash = passwordHash,
            Email = email?.Trim(),
            Role = role,
            AccountStatus = AccountStatus.Active,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
    }

    public void SetStatus(AccountStatus status)
    {
        AccountStatus = status;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void UpdatePassword(string newHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newHash);
        PasswordHash = newHash;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public bool IsActive => AccountStatus == AccountStatus.Active;
}
