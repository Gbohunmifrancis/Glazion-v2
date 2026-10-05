namespace Glazion.Domain.Entities;

public sealed class CaptureCode
{
    public Guid Id { get; private set; }
    public string Code { get; private set; } = string.Empty; // plain code — shown once
    public string CodeHash { get; private set; } = string.Empty; // SHA-256 hash stored
    public string MaskedSuffix { get; private set; } = string.Empty; // last 4 chars for display
    public Guid AssignedUserId { get; private set; }
    public AppUser AssignedUser { get; private set; } = null!;
    public string? LabelPrefix { get; private set; }
    public Guid? InstructionVersionId { get; private set; }
    public InstructionVersion? InstructionVersion { get; private set; }
    public Guid? DefaultTileVariantId { get; private set; }
    public TileVariant? DefaultTileVariant { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ExpiresAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public Guid? RevokedByUserId { get; private set; }

    public IReadOnlyCollection<CodeRecipe> Recipes { get; private set; } = new List<CodeRecipe>();
    public IReadOnlyCollection<Upload> Uploads { get; private set; } = new List<Upload>();

    private CaptureCode() { }

    public static CaptureCode Create(
        string code,
        string codeHash,
        string maskedSuffix,
        Guid assignedUserId,
        string? labelPrefix,
        Guid? instructionVersionId,
        Guid? defaultTileVariantId,
        DateTimeOffset? expiresAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(codeHash);

        return new CaptureCode
        {
            Id = Guid.NewGuid(),
            Code = code,
            CodeHash = codeHash,
            MaskedSuffix = maskedSuffix,
            AssignedUserId = assignedUserId,
            LabelPrefix = labelPrefix?.Trim(),
            InstructionVersionId = instructionVersionId,
            DefaultTileVariantId = defaultTileVariantId,
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow,
            ExpiresAt = expiresAt
        };
    }

    public void Revoke(Guid revokedByUserId)
    {
        IsActive = false;
        RevokedAt = DateTimeOffset.UtcNow;
        RevokedByUserId = revokedByUserId;
    }

    public bool IsEffectivelyActive =>
        IsActive && (ExpiresAt is null || ExpiresAt > DateTimeOffset.UtcNow);
}
