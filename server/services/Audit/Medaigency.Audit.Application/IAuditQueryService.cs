namespace Medaigency.Audit.Application;

public interface IAuditQueryService
{
    /// <summary>Newest entries first. Defaults to 50 and never returns more than 100.</summary>
    Task<IReadOnlyList<AuditEntryDto>> GetRecentAsync(int? count, CancellationToken cancellationToken);
}
