namespace Medaigency.Routing.Domain;

/// <summary>Ranks organisations for one needed capability: covers the area first, then distance, spare capacity and local units.</summary>
public static class ResponderRanking
{
    public const int CandidatesPerCapability = 3;

    public static IReadOnlyList<RankedResponder> Rank(
        string capability, string governorate, IncidentReport report, IReadOnlyList<ResponderProfile> responders) =>
        [.. responders
            .Where(r => r.Capabilities.Contains(capability))
            .Select(r => Score(r, capability, governorate, report))
            .OrderByDescending(r => r.Score)
            .ThenBy(r => r.DistanceKm ?? double.MaxValue)
            .ThenBy(r => r.Name, StringComparer.Ordinal)
            .Take(CandidatesPerCapability)];

    private static RankedResponder Score(ResponderProfile responder, string capability, string governorate, IncidentReport report)
    {
        var score = 0;
        List<RankingReason> reasons = [];
        var covers = responder.Coverage.Contains(governorate);
        if (covers)
        {
            score += 50;
            reasons.Add(new("covers", governorate));
        }
        else
        {
            reasons.Add(new("outside-coverage", governorate));
        }

        double? distance = null;
        if (responder is { Latitude: { } latitude, Longitude: { } longitude })
        {
            distance = Math.Round(Geography.DistanceKm(report.Latitude, report.Longitude, latitude, longitude), 1);
            score += Math.Max(0, 40 - (int)distance.Value);
            reasons.Add(new("distance", distance.Value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)));
        }
        else
        {
            score -= 5;
            reasons.Add(new("no-location"));
        }

        var offering = responder.Offerings.FirstOrDefault(o => o.Capability == capability);
        if (offering?.Capacity is { } capacity)
        {
            score += capacity > 0 ? 10 : -20;
            reasons.Add(new(capacity > 0 ? "capacity" : "no-capacity", capacity.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        if (responder.Type is "FieldUnit" or "Facility")
        {
            score += 5;
            reasons.Add(new("local-unit"));
        }

        return new RankedResponder(
            responder.Id, responder.Name, responder.Type, score, distance, covers, offering, responder.ContactName, responder.ContactPhone, reasons);
    }
}
