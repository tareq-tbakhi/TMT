using Medaigency.Identity.Domain;
using Medaigency.SharedKernel;

namespace Medaigency.Identity.Application;

public interface IUserProfileRepository : IReadRepository<UserProfile>, IWriteRepository<UserProfile>
{
    Task<UserProfile?> GetBySubjectAsync(string subject, CancellationToken cancellationToken);

    Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken);

    Task<IReadOnlyList<UserProfile>> ListByOrganizationAsync(Guid organizationId, CancellationToken cancellationToken);

    Task<int> CountByOrganizationAsync(Guid organizationId, CancellationToken cancellationToken);
}
