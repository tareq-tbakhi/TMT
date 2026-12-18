using Medaigency.Audit.Domain;

namespace Medaigency.Audit.Application;

public interface IAuditRepository
{
    Task<IReadOnlyList<AuditEntry>> GetRecentAsync(int count, CancellationToken cancellationToken);
}
