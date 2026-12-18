using Medaigency.Audit.Application;
using Medaigency.Audit.Domain;
using Microsoft.EntityFrameworkCore;

namespace Medaigency.Audit.Infrastructure;

internal sealed class AuditRepository(AuditDbContext db) : IAuditRepository
{
    public async Task<IReadOnlyList<AuditEntry>> GetRecentAsync(int count, CancellationToken cancellationToken) =>
        await db.AuditEntries.AsNoTracking().OrderByDescending(e => e.OccurredAt).Take(count).ToListAsync(cancellationToken);
}
