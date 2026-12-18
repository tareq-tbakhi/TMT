namespace Medaigency.Identity.Application;

/// <summary>Port to the Organizations service. Implemented over gRPC in Infrastructure.</summary>
public interface IOrganizationDirectory
{
    Task<string?> GetOrganizationNameAsync(Guid organizationId, CancellationToken cancellationToken);
}
