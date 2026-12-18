using Medaigency.Incidents.Domain;
using Medaigency.SharedKernel;

namespace Medaigency.Incidents.Application;

/// <summary>Read side of incidents.</summary>
public interface IIncidentQueries
{
    Task<IReadOnlyList<IncidentDto>> ListAsync(IncidentStatus? status, Guid? organizationId, CancellationToken cancellationToken);

    Task<Result<IncidentDetailDto>> GetAsync(Guid id, CancellationToken cancellationToken);
}

internal sealed class IncidentQueries(IIncidentRepository incidents) : IIncidentQueries
{
    /// <summary>The map and the board show the latest incidents; older ones are reached through search later.</summary>
    public const int ListLimit = 200;

    public Task<IReadOnlyList<IncidentDto>> ListAsync(IncidentStatus? status, Guid? organizationId, CancellationToken cancellationToken) =>
        incidents.ListAsync(status, organizationId, ListLimit, cancellationToken);

    public async Task<Result<IncidentDetailDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await incidents.GetReadOnlyAsync(id, cancellationToken) is { } incident
            ? Result<IncidentDetailDto>.Success(new(incident.ToDto(), incident.RoutingJson))
            : Result<IncidentDetailDto>.Failure(Error.NotFound);
}
