using Google.Protobuf;
using Grpc.Core;
using Medaigency.Contracts.Routing.V1;
using Medaigency.Incidents.Application;
using Medaigency.Incidents.Domain;
using Medaigency.SharedKernel;
using Microsoft.Extensions.Logging;

namespace Medaigency.Incidents.Infrastructure;

/// <summary>Calls the Routing service. If it is slow or down, the incident is still recorded, unscored, for a coordinator (degraded mode).</summary>
internal sealed partial class GrpcIncidentRouter(IncidentRouting.IncidentRoutingClient client, ILogger<GrpcIncidentRouter> logger) : IIncidentRouter
{
    private static readonly JsonFormatter Json = new(JsonFormatter.Settings.Default.WithFormatDefaultValues(true));

    public async Task<Result<RoutingDecision>> RouteAsync(string text, double latitude, double longitude, CancellationToken cancellationToken)
    {
        RouteReply reply;
        try
        {
            reply = await client.RouteAsync(
                new RouteRequest { Text = text, Latitude = latitude, Longitude = longitude },
                deadline: DateTime.UtcNow.AddSeconds(5),
                cancellationToken: cancellationToken);
        }
        catch (RpcException exception) when (exception.StatusCode == StatusCode.InvalidArgument)
        {
            return Result<RoutingDecision>.Failure(Error.Validation(exception.Status.Detail));
        }
        catch (RpcException exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Any other router failure (down, slow, refused, a bug) must not lose the report.
            LogRouterUnavailable(logger, exception.StatusCode);
            return Result<RoutingDecision>.Success(RoutingDecision.Unavailable("unknown"));
        }

        var classification = reply.Classification;
        ProposedResponder[] proposals =
        [
            .. reply.Routes.SelectMany(route => route.Candidates.Select((candidate, index) =>
                new ProposedResponder(Guid.Parse(candidate.OrganizationId), candidate.Name, route.Capability, candidate.Score, index + 1))),
        ];
        return Result<RoutingDecision>.Success(new RoutingDecision(
            classification.IncidentType,
            Enum.TryParse<Severity>(classification.Severity, out var severity) ? severity : Severity.High,
            classification.Confidence,
            classification.NeedsReview,
            classification.Model,
            reply.Governorate,
            proposals,
            Json.Format(reply)));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Router unavailable ({StatusCode}); the incident is recorded unscored.")]
    private static partial void LogRouterUnavailable(ILogger logger, StatusCode statusCode);
}
