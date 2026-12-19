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

    public async Task<bool> IsWithinAsync(Guid id, Guid root, CancellationToken cancellationToken)
    {
        Guid? current = id;
        for (var depth = 0; current is { } currentId && depth < 16; depth++)
        {
            if (currentId == root)
            {
                return true;
            }

            current = (await organizations.GetReadOnlyAsync(currentId, cancellationToken))?.ParentId;
        }

        return false;
    }
}
