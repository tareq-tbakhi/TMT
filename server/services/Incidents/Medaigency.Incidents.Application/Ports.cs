using Medaigency.Incidents.Domain;
using Medaigency.SharedKernel;

namespace Medaigency.Incidents.Application;

/// <summary>Asks the Routing service to classify a report and propose organisations. Returns Unavailable when it cannot answer.</summary>
public interface IIncidentRouter
{
    Task<Result<RoutingDecision>> RouteAsync(string text, double latitude, double longitude, CancellationToken cancellationToken);
}

public interface IIncidentRepository : IReadRepository<Incident>, IWriteRepository<Incident>
{
    Task<Incident?> GetReadOnlyAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Newest first, at most <paramref name="limit"/>, without the router JSON (the detail view loads that).</summary>
    Task<IReadOnlyList<IncidentDto>> ListAsync(IncidentStatus? status, Guid? organizationId, int limit, CancellationToken cancellationToken);
}
