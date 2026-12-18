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

    public void Add(UserProfile entity) => db.UserProfiles.Add(entity);
}
