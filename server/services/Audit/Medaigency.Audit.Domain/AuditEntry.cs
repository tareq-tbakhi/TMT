using Medaigency.SharedKernel;

namespace Medaigency.Audit.Domain;

/// <summary>One record of who viewed, changed or exported what. Entries are only ever added.</summary>
public sealed class AuditEntry(string actorSubject, string action, string resource) : Entity
{
    public string ActorSubject { get; private set; } = actorSubject;

    public string Action { get; private set; } = action;

    public string Resource { get; private set; } = resource;

    public DateTimeOffset OccurredAt { get; private set; } = DateTimeOffset.UtcNow;
}
