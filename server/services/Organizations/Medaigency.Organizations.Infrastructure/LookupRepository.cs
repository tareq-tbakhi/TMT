using Medaigency.Organizations.Application;
using Medaigency.Organizations.Domain;
using Microsoft.EntityFrameworkCore;

namespace Medaigency.Organizations.Infrastructure;

internal sealed class LookupRepository(OrganizationsDbContext db) : ILookupRepository
{
    public Task<Lookup?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        db.Lookups.FirstOrDefaultAsync(l => l.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Lookup>> ListAsync(bool includeInactive, CancellationToken cancellationToken) =>
        await db.Lookups.AsNoTracking()
            .Where(l => includeInactive || l.IsActive)
            .OrderBy(l => l.Kind).ThenBy(l => l.Category).ThenBy(l => l.NameEn)
            .ToListAsync(cancellationToken);

    public Task<bool> ExistsAsync(LookupKind kind, string code, CancellationToken cancellationToken) =>
        db.Lookups.AnyAsync(l => l.Kind == kind && l.Code == code, cancellationToken);

    public void Add(Lookup entity) => db.Lookups.Add(entity);
}
