namespace Glazion.Domain.Entities;

public sealed class TileVariant
{
    public Guid Id { get; private set; }
    public string Key { get; private set; } = string.Empty;  // e.g. "white", "off_white", "pink"
    public string Label { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private TileVariant() { }

    public static TileVariant Create(string key, string label) =>
        new()
        {
            Id = Guid.NewGuid(),
            Key = key.Trim().ToLowerInvariant(),
            Label = label.Trim(),
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow
        };
}
