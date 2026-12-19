using Medaigency.Identity.Application;
using Medaigency.Identity.Domain;
using Microsoft.EntityFrameworkCore;

namespace Medaigency.Identity.Infrastructure;

internal sealed class UserProfileRepository(IdentityServiceDbContext db) : IUserProfileRepository
{
    public Task<UserProfile?> GetBySubjectAsync(string subject, CancellationToken cancellationToken) =>
        db.UserProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.Subject == subject, cancellationToken);

    public Task<UserProfile?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        db.UserProfiles.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken) =>
        db.UserProfiles.AnyAsync(p => p.Email == email, cancellationToken);

    public async Task<IReadOnlyList<UserProfile>> ListByOrganizationAsync(Guid organizationId, CancellationToken cancellationToken) =>
        await db.UserProfiles.AsNoTracking()
            .Where(p => p.OrganizationId == organizationId)
            .OrderBy(p => p.LastName).ThenBy(p => p.FirstName)
            .ToListAsync(cancellationToken);

    public Task<int> CountByOrganizationAsync(Guid organizationId, CancellationToken cancellationToken) =>
        db.UserProfiles.CountAsync(p => p.OrganizationId == organizationId, cancellationToken);

    public async Task<IReadOnlyList<UserProfile>> ListExpiredAsync(DateOnly today, int limit, CancellationToken cancellationToken) =>
        await db.UserProfiles
            .Where(p => p.AccessUntil != null && p.AccessUntil < today && !p.IsDisabled)
            .OrderBy(p => p.AccessUntil)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public Task<bool> AnyInTeamAsync(Guid teamId, CancellationToken cancellationToken) =>
        db.UserProfiles.AnyAsync(p => p.TeamId == teamId, cancellationToken);

    public void Add(UserProfile entity) => db.UserProfiles.Add(entity);
}

internal sealed class FieldTeamRepository(IdentityServiceDbContext db) : IFieldTeamRepository
{
    public Task<FieldTeam?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        db.FieldTeams.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public async Task<IReadOnlyList<(FieldTeam Team, int Members)>> ListByOrganizationAsync(Guid organizationId, CancellationToken cancellationToken) =>
        [.. (await db.FieldTeams.AsNoTracking()
                .Where(t => t.OrganizationId == organizationId)
                .OrderBy(t => t.Name)
                .Select(t => new { Team = t, Members = db.UserProfiles.Count(p => p.TeamId == t.Id) })
                .ToListAsync(cancellationToken))
            .Select(row => (row.Team, row.Members))];

    public void Add(FieldTeam entity) => db.FieldTeams.Add(entity);

    public void Remove(FieldTeam team) => db.FieldTeams.Remove(team);
}
