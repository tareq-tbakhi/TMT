namespace Medaigency.Audit.Application;

public sealed record AuditEntryDto(Guid Id, string ActorSubject, string Action, string Resource, DateTimeOffset OccurredAt);
