using Medaigency.Identity.Domain;

namespace Medaigency.Identity.Application;

public interface IUserProfileRepository
{
    Task<UserProfile?> GetBySubjectAsync(string subject, CancellationToken cancellationToken);
}
