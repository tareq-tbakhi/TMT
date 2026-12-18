using Medaigency.Organizations.Domain;
using Medaigency.SharedKernel;

namespace Medaigency.Organizations.Application;

public interface IOrganizationRepository : IReadRepository<Organization>, IWriteRepository<Organization>
{
    /// <summary>Reads one organisation without tracking it for changes.</summary>
    Task<Organization?> GetReadOnlyAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Organization>> ListAsync(OrganizationStatus? status, CancellationToken cancellationToken);
}
