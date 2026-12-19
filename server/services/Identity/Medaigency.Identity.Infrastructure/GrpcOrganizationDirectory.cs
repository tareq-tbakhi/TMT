using Grpc.Core;
using Medaigency.Contracts.Organizations.V1;
using Medaigency.Identity.Application;

namespace Medaigency.Identity.Infrastructure;

internal sealed class GrpcOrganizationDirectory(OrganizationDirectory.OrganizationDirectoryClient client) : IOrganizationDirectory
{
    public async Task<OrganizationInfo?> GetAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        try
        {
            var reply = await client.GetOrganizationAsync(
                new GetOrganizationRequest { Id = organizationId.ToString() },
                deadline: DateTime.UtcNow.AddSeconds(2),
                cancellationToken: cancellationToken);
            return new OrganizationInfo(Guid.Parse(reply.Id), reply.Name, reply.Type, reply.Status, [.. reply.AncestorIds.Select(Guid.Parse)], [.. reply.Capabilities],
                reply.ChainApproved, reply.MaxUsers, [.. reply.Coverage], [.. reply.FieldTeamTypes], reply.PartnerAccountDays);
        }
        catch (RpcException exception) when (exception.StatusCode is StatusCode.NotFound or StatusCode.DeadlineExceeded or StatusCode.Unavailable)
        {
            // Not found, slow or down: callers treat it as no such organisation, which denies anything that needs one.
            return null;
        }
    }

    public async Task<IReadOnlyList<string>?> ActiveLookupCodesAsync(string kind, CancellationToken cancellationToken)
    {
        try
        {
            var reply = await client.ListLookupCodesAsync(new ListLookupCodesRequest { Kind = kind }, deadline: DateTime.UtcNow.AddSeconds(2), cancellationToken: cancellationToken);
            return [.. reply.Codes];
        }
        catch (RpcException exception) when (exception.StatusCode is StatusCode.DeadlineExceeded or StatusCode.Unavailable)
        {
            return null;
        }
    }
}
