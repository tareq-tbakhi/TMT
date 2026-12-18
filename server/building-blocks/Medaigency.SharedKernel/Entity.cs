namespace Medaigency.SharedKernel;

/// <summary>Base type for all entities. Ids are time-ordered (UUID v7) so inserts stay index-friendly.</summary>
public abstract class Entity
{
    public Guid Id { get; protected init; } = Guid.CreateVersion7();
}
