using Medaigency.Organizations.Domain;
using Medaigency.SharedKernel;

namespace Medaigency.Organizations.Application;

/// <summary>Read side of the stakeholder module.</summary>
public interface IOrganizationService
{
    Task<Result<OrganizationDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<OrganizationSummaryDto>> ListAsync(OrganizationStatus? status, CancellationToken cancellationToken);

    Task<IReadOnlyList<OrganizationDto>> ListForReviewAsync(CancellationToken cancellationToken);

    /// <summary>True when the organisation is <paramref name="root"/> or below it.</summary>
    Task<bool> IsWithinAsync(Guid id, Guid root, CancellationToken cancellationToken);

    /// <summary>The organisations above, from <paramref name="parentId"/> up to the root, and whether all are approved.</summary>
    Task<OrganizationChain> AncestorsAsync(Guid? parentId, CancellationToken cancellationToken);

    /// <summary>The organisation and every unit below it: an organisation admin's own workspace.</summary>
    Task<IReadOnlyList<OrganizationDto>> ListWithinAsync(Guid root, CancellationToken cancellationToken);
}

public sealed record OrganizationChain(IReadOnlyList<Guid> Ids, bool Approved);
