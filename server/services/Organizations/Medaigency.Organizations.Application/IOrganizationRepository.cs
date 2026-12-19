using Medaigency.Organizations.Domain;
using Medaigency.SharedKernel;

namespace Medaigency.Organizations.Application;

public sealed record OrganizationLink(Guid? ParentId, OrganizationStatus Status);

public interface IOrganizationRepository : IReadRepository<Organization>, IWriteRepository<Organization>
{
    /// <summary>Reads one organisation without tracking it for changes.</summary>
    Task<Organization?> GetReadOnlyAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Only the parent and status, for walking up the tree; null when there is no such organisation.</summary>
    Task<OrganizationLink?> GetLinkAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Organization>> ListAsync(OrganizationStatus? status, CancellationToken cancellationToken);

    /// <summary>The list fields only, read without loading descriptions, sites, contacts or permissions.</summary>
    Task<IReadOnlyList<OrganizationSummaryDto>> ListSummariesAsync(OrganizationStatus? status, CancellationToken cancellationToken);

    /// <summary>Organisations the EOC Supervisor must look at: pending registrations and waiting change requests.</summary>
    Task<IReadOnlyList<Organization>> ListForReviewAsync(CancellationToken cancellationToken);
}
