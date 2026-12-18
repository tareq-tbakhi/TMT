using Medaigency.Organizations.Domain;
using Medaigency.SharedKernel;

namespace Medaigency.Organizations.Application;

internal sealed class OrganizationService(IOrganizationRepository organizations) : IOrganizationService
{
    public async Task<Result<OrganizationDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await organizations.GetReadOnlyAsync(id, cancellationToken) is { } organization
            ? Result<OrganizationDto>.Success(organization.ToDto())
            : Result<OrganizationDto>.Failure(Error.NotFound);

    public async Task<IReadOnlyList<OrganizationDto>> ListAsync(OrganizationStatus? status, CancellationToken cancellationToken) =>
        [.. (await organizations.ListAsync(status, cancellationToken)).Select(organization => organization.ToDto())];
}
