using Medaigency.Routing.Domain;
using Medaigency.SharedKernel;

namespace Medaigency.Routing.Application;

/// <summary>Classifies a report and proposes the best organisations for each needed capability. A coordinator confirms.</summary>
public interface IIncidentRouter
{
    Task<Result<RoutingResult>> RouteAsync(IncidentReport report, CancellationToken cancellationToken);
}

internal sealed class IncidentRouter(IIncidentClassifier classifier, IResponderDirectory directory) : IIncidentRouter
{
    public async Task<Result<RoutingResult>> RouteAsync(IncidentReport report, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(report.Text) || report.Text.Length > IncidentReport.MaxTextLength)
        {
            return Result<RoutingResult>.Failure(Error.Validation($"A report of up to {IncidentReport.MaxTextLength} characters is required."));
        }

        if (!report.IsInsideServiceExtent)
        {
            return Result<RoutingResult>.Failure(Error.Validation("The location must be inside the West Bank or the Gaza Strip."));
        }

        var classification = classifier.Classify(report.Text);
        var governorate = Geography.NearestGovernorate(report.Latitude, report.Longitude);
        var responders = classification.NeededCapabilities.Count == 0 ? [] : await directory.GetApprovedAsync(cancellationToken);
        CapabilityRoute[] routes =
        [
            .. classification.NeededCapabilities.Select(capability =>
                new CapabilityRoute(capability, ResponderRanking.Rank(capability, governorate, report, responders))),
        ];
        return Result<RoutingResult>.Success(new RoutingResult(classification, governorate, routes));
    }
}
