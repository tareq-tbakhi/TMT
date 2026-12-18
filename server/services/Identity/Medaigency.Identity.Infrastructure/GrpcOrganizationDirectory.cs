using Grpc.Core;
using Medaigency.Contracts.Organizations.V1;
using Medaigency.Identity.Application;

namespace Medaigency.Identity.Infrastructure;

internal sealed class GrpcOrganizationDirectory(OrganizationDirectory.OrganizationDirectoryClient client) : IOrganizationDirectory
{
    public async Task<string?> GetOrganizationNameAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        try
        {
            var reply = await client.GetOrganizationAsync(
                new GetOrganizationRequest { Id = organizationId.ToString() },
                deadline: DateTime.UtcNow.AddSeconds(2),
                cancellationToken: cancellationToken);
            return reply.Name;
        }
        catch (RpcException exception) when (exception.StatusCode is StatusCode.NotFound or StatusCode.DeadlineExceeded or StatusCode.Unavailable)
        {
            // The profile still loads when the Organizations service is slow or down; the name shows as unavailable.
            return null;
        }
    }
}
