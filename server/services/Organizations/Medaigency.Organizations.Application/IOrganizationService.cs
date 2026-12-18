using Medaigency.Organizations.Domain;
using Medaigency.SharedKernel;

namespace Medaigency.Organizations.Application;

/// <summary>Read side of the stakeholder module.</summary>
public interface IOrganizationService
{
    Task<Result<OrganizationDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<OrganizationDto>> ListAsync(OrganizationStatus? status, CancellationToken cancellationToken);
}
