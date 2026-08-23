namespace PracticePlatform.Domain.Common;

/// <summary>
/// Base type for all persisted entities. Ids are UUIDv7 so primary keys are
/// time-ordered (index-friendly in PostgreSQL) and generated client-side,
/// which lets the audit trail reference an entity id before its first save.
/// </summary>
public abstract class Entity
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
}
