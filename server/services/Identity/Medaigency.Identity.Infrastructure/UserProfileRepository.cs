using Medaigency.Identity.Application;
using Medaigency.Identity.Domain;
using Microsoft.EntityFrameworkCore;

namespace Medaigency.Identity.Infrastructure;

internal sealed class UserProfileRepository(IdentityServiceDbContext db) : IUserProfileRepository
{
    public Task<UserProfile?> GetBySubjectAsync(string subject, CancellationToken cancellationToken) =>
        db.UserProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.Subject == subject, cancellationToken);
}
