using Medaigency.Incidents.Application;
using Medaigency.Incidents.Domain;
using Microsoft.EntityFrameworkCore;

namespace Medaigency.Incidents.Infrastructure;

internal sealed class IncidentRepository(IncidentsDbContext db) : IIncidentRepository
{
    public Task<Incident?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        db.Incidents.FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

    public Task<Incident?> GetReadOnlyAsync(Guid id, CancellationToken cancellationToken) =>
        db.Incidents.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

    // Projected in SQL: the router JSON stays in the database, and assignments load in a second query instead of repeating each incident row.
    public async Task<IReadOnlyList<IncidentDto>> ListAsync(IncidentStatus? status, Guid? organizationId, int limit, CancellationToken cancellationToken) =>
        await db.Incidents
            .Where(i => status == null || i.Status == status)
            .Where(i => organizationId == null || i.Assignments.Any(a => a.OrganizationId == organizationId))
            .OrderByDescending(i => i.ReportedAt)
            .Take(limit)
            .Select(i => new IncidentDto(
                i.Id,
                IncidentMapping.FormatNumber(i.Number),
                i.Title,
                i.Description,
                i.Latitude,
                i.Longitude,
                i.Governorate,
                i.IncidentType,
                i.Severity,
                i.Confidence,
                i.NeedsReview,
                i.Model,
                i.Status,
                i.ReportedAt,
                i.StatusReason,
                i.Assignments.Select(a => new AssignmentDto(a.Id, a.OrganizationId, a.OrganizationName, a.Capability, a.Score, a.Rank, a.Status, a.RequestedAt)).ToList()))
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

    public void Add(Incident entity) => db.Incidents.Add(entity);
}
