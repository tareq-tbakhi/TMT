using Medaigency.Organizations.Application;
using Medaigency.Organizations.Domain;
using Microsoft.EntityFrameworkCore;

namespace Medaigency.Organizations.Infrastructure;

internal sealed class OrganizationRepository(OrganizationsDbContext db) : IOrganizationRepository
{
    public Task<Organization?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        db.Organizations.FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

    public Task<Organization?> GetReadOnlyAsync(Guid id, CancellationToken cancellationToken) =>
        db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Organization>> ListAsync(OrganizationStatus? status, CancellationToken cancellationToken) =>
        await db.Organizations.AsNoTracking()
            .Where(o => status == null || o.Status == status)
            .OrderBy(o => o.Name)
            .ToListAsync(cancellationToken);

    public void Add(Organization entity) => db.Organizations.Add(entity);
}
