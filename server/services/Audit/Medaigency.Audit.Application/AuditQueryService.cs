namespace Medaigency.Audit.Application;

internal sealed class AuditQueryService(IAuditRepository entries) : IAuditQueryService
{
    private const int DefaultCount = 50;
    private const int MaxCount = 100;

    public async Task<IReadOnlyList<AuditEntryDto>> GetRecentAsync(int? count, CancellationToken cancellationToken)
    {
        var recent = await entries.GetRecentAsync(Math.Clamp(count ?? DefaultCount, 1, MaxCount), cancellationToken);
        return [.. recent.Select(e => new AuditEntryDto(e.Id, e.ActorSubject, e.Action, e.Resource, e.OccurredAt))];
    }
}
