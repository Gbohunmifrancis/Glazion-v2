namespace Glazion.Domain.Entities;

public sealed class AuditEvent
{
    public Guid Id { get; private set; }
    public string EntityType { get; private set; } = string.Empty;
    public Guid EntityId { get; private set; }
    public Guid? ActorId { get; private set; }
    public string Action { get; private set; } = string.Empty;
    public string? OldValueJson { get; private set; }
    public string? NewValueJson { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }

    private AuditEvent() { }

    public static AuditEvent Create(
        string entityType,
        Guid entityId,
        Guid? actorId,
        string action,
        string? oldValueJson = null,
        string? newValueJson = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entityType);
        ArgumentException.ThrowIfNullOrWhiteSpace(action);

        return new AuditEvent
        {
            Id = Guid.NewGuid(),
            EntityType = entityType,
            EntityId = entityId,
            ActorId = actorId,
            Action = action,
            OldValueJson = oldValueJson,
            NewValueJson = newValueJson,
            OccurredAt = DateTimeOffset.UtcNow
        };
    }
}
