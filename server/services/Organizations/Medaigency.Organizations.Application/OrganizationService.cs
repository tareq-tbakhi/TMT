using Medaigency.Organizations.Domain;
using Medaigency.SharedKernel;

namespace Medaigency.Organizations.Application;

internal sealed class OrganizationService(IOrganizationRepository organizations) : IOrganizationService
{
    public async Task<Result<OrganizationDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await organizations.GetReadOnlyAsync(id, cancellationToken) is { } organization
            ? Result<OrganizationDto>.Success(organization.ToDto())
            : Result<OrganizationDto>.Failure(Error.NotFound);

    public async Task<IReadOnlyList<OrganizationDto>> ListWithinAsync(Guid root, CancellationToken cancellationToken)
    {
        var all = await organizations.ListAsync(null, cancellationToken);
        var inside = new HashSet<Guid> { root };
        // Parents can come after their children in the list: repeat until nothing new joins (the tree is a few levels deep).
        for (var grew = true; grew;)
        {
            grew = false;
            foreach (var organization in all)
            {
                if (organization.ParentId is { } parentId && inside.Contains(parentId) && inside.Add(organization.Id))
                {
                    grew = true;
                }
            }
        }

        return [.. all.Where(o => inside.Contains(o.Id)).Select(o => o.ToDto())];
    }

    public Task<IReadOnlyList<OrganizationSummaryDto>> ListAsync(OrganizationStatus? status, CancellationToken cancellationToken) =>
        organizations.ListSummariesAsync(status, cancellationToken);

    public async Task<IReadOnlyList<OrganizationDto>> ListForReviewAsync(CancellationToken cancellationToken) =>
        [.. (await organizations.ListForReviewAsync(cancellationToken)).Select(organization => organization.ToDto())];

    public async Task<bool> IsWithinAsync(Guid id, Guid root, CancellationToken cancellationToken) =>
        id == root || (await organizations.GetLinkAsync(id, cancellationToken) is { } link && (await AncestorsAsync(link.ParentId, cancellationToken)).Ids.Contains(root));

    public async Task<OrganizationChain> AncestorsAsync(Guid? parentId, CancellationToken cancellationToken)
    {
        // The tree is a few levels deep; the guard stops a corrupt cycle, which then counts as not approved.
        var ids = new List<Guid>();
        var approved = true;
        for (var current = parentId; current is { } currentId; )
        {
            if (ids.Count == MaxDepth)
            {
                return new OrganizationChain(ids, false);
            }

            ids.Add(currentId);
            var link = await organizations.GetLinkAsync(currentId, cancellationToken);
            approved &= link?.Status == OrganizationStatus.Approved;
            current = link?.ParentId;
        }

        return new OrganizationChain(ids, approved);
    }

    private const int MaxDepth = 16;
}
