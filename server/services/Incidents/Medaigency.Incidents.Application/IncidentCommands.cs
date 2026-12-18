using Medaigency.Incidents.Domain;
using Medaigency.SharedKernel;

namespace Medaigency.Incidents.Application;

public sealed record ReportIncidentCommand(string Title, string Description, double Latitude, double Longitude);

public sealed record CancelIncidentCommand(string Reason);

/// <summary>Write side: report (classify and route), request a proposed organisation, close, cancel. <c>actor</c> is the caller's Keycloak subject.</summary>
public interface IIncidentCommands
{
    Task<Result<IncidentDetailDto>> ReportAsync(ReportIncidentCommand command, string actor, CancellationToken cancellationToken);

    Task<Result> RequestAssignmentAsync(Guid incidentId, Guid assignmentId, string actor, CancellationToken cancellationToken);

    Task<Result> CloseAsync(Guid incidentId, string actor, CancellationToken cancellationToken);

    Task<Result> CancelAsync(Guid incidentId, CancelIncidentCommand command, string actor, CancellationToken cancellationToken);
}

internal sealed class IncidentCommands(IIncidentRepository incidents, IIncidentRouter router, IUnitOfWork unitOfWork, TimeProvider clock) : IIncidentCommands
{
    public async Task<Result<IncidentDetailDto>> ReportAsync(ReportIncidentCommand command, string actor, CancellationToken cancellationToken)
    {
        var valid = Incident.Validate(command.Title, command.Description, command.Latitude, command.Longitude);
        if (!valid.IsSuccess)
        {
            return Result<IncidentDetailDto>.Failure(valid.Error!);
        }

        // The router reads title and description together, as a person would.
        var routed = await router.RouteAsync($"{command.Title.Trim()}. {command.Description.Trim()}", command.Latitude, command.Longitude, cancellationToken);
        if (!routed.IsSuccess)
        {
            return Result<IncidentDetailDto>.Failure(routed.Error);
        }

        var reported = Incident.Report(command.Title, command.Description, command.Latitude, command.Longitude, routed.Value, actor, clock.GetUtcNow());
        if (!reported.IsSuccess)
        {
            return Result<IncidentDetailDto>.Failure(reported.Error);
        }

        incidents.Add(reported.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<IncidentDetailDto>.Success(new(reported.Value.ToDto(), reported.Value.RoutingJson));
    }

    public Task<Result> RequestAssignmentAsync(Guid incidentId, Guid assignmentId, string actor, CancellationToken cancellationToken) =>
        ChangeAsync(incidentId, (incident, now) => incident.RequestAssignment(assignmentId, actor, now), cancellationToken);

    public Task<Result> CloseAsync(Guid incidentId, string actor, CancellationToken cancellationToken) =>
        ChangeAsync(incidentId, (incident, now) => incident.Close(actor, now), cancellationToken);

    public Task<Result> CancelAsync(Guid incidentId, CancelIncidentCommand command, string actor, CancellationToken cancellationToken) =>
        ChangeAsync(incidentId, (incident, now) => incident.Cancel(command.Reason, actor, now), cancellationToken);

    private async Task<Result> ChangeAsync(Guid id, Func<Incident, DateTimeOffset, Result> change, CancellationToken cancellationToken)
    {
        if (await incidents.GetForUpdateAsync(id, cancellationToken) is not { } incident)
        {
            return Result.Failure(Error.NotFound);
        }

        var result = change(incident, clock.GetUtcNow());
        if (result.IsSuccess)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return result;
    }
}
