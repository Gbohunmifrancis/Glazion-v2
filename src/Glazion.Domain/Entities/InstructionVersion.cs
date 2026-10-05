namespace Glazion.Domain.Entities;

public sealed class InstructionVersion
{
    public Guid Id { get; private set; }
    public string VersionTag { get; private set; } = string.Empty;  // e.g. "v1", "v2"
    public string Title { get; private set; } = string.Empty;
    public string ContentJson { get; private set; } = "{}"; // JSONB — structured instructions
    public bool IsPublished { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? PublishedAt { get; private set; }

    private InstructionVersion() { }

    public static InstructionVersion Create(string versionTag, string title, string contentJson) =>
        new()
        {
            Id = Guid.NewGuid(),
            VersionTag = versionTag.Trim(),
            Title = title.Trim(),
            ContentJson = contentJson,
            IsPublished = false,
            CreatedAt = DateTimeOffset.UtcNow
        };

    public void Publish()
    {
        IsPublished = true;
        PublishedAt = DateTimeOffset.UtcNow;
    }
}
