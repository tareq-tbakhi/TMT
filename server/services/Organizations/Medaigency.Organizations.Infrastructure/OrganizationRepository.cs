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

    public Task<OrganizationLink?> GetLinkAsync(Guid id, CancellationToken cancellationToken) =>
        db.Organizations.AsNoTracking().Where(o => o.Id == id).Select(o => new OrganizationLink(o.ParentId, o.Status)).FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Organization>> ListAsync(OrganizationStatus? status, CancellationToken cancellationToken) =>
        await db.Organizations.AsNoTracking()
            .Where(o => status == null || o.Status == status)
            .OrderBy(o => o.Name)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<OrganizationSummaryDto>> ListSummariesAsync(OrganizationStatus? status, CancellationToken cancellationToken) =>
        await db.Organizations.AsNoTracking()
            .Where(o => status == null || o.Status == status)
            .OrderBy(o => o.Name)
            .Select(o => new OrganizationSummaryDto(
                o.Id, o.Name, o.NameAr, o.Type, o.ParentId, o.Status, o.BriefDescription, o.BriefDescriptionAr, o.Capabilities, o.Coverage,
                o.Latitude, o.Longitude, o.Offerings, o.ContactName, o.ContactPhone, o.ContactEmail, o.PendingChange != null))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Organization>> ListForReviewAsync(CancellationToken cancellationToken) =>
        await db.Organizations.AsNoTracking()
            .Where(o => o.Status == OrganizationStatus.Pending || o.PendingChange != null)
            .OrderBy(o => o.RegisteredAt)
            .ToListAsync(cancellationToken);

    public void Add(Organization entity) => db.Organizations.Add(entity);
}
