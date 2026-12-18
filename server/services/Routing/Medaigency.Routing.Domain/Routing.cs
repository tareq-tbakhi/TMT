namespace Medaigency.Routing.Domain;

public enum Severity
{
    Low,
    Medium,
    High,
    Critical,
}

/// <summary>An incident report to classify and route. Text is free Arabic or English.</summary>
public sealed record IncidentReport(string Text, double Latitude, double Longitude)
{
    /// <summary>An incident title (200) and description (2,000) joined, with room to spare.</summary>
    public const int MaxTextLength = 2300;

    /// <summary>The service area: the West Bank, including East Jerusalem, and the Gaza Strip (D1.1 §9.1).</summary>
    public bool IsInsideServiceExtent => Latitude is >= 31.2 and <= 32.6 && Longitude is >= 34.2 and <= 35.6;
}

/// <summary>What the classifier decided, with the evidence, so a coordinator can check it (FR-AI-01).</summary>
public sealed record Classification(
    string IncidentType,
    Severity Severity,
    IReadOnlyList<string> NeededCapabilities,
    double Confidence,
    IReadOnlyList<string> MatchedTerms,
    bool NeedsReview,
    string Model);

public sealed record ResponderOffering(string Capability, string Description, int? Capacity);

/// <summary>An approved organisation as the router sees it.</summary>
public sealed record ResponderProfile(
    Guid Id,
    string Name,
    string Type,
    IReadOnlyList<string> Capabilities,
    IReadOnlyList<string> Coverage,
    double? Latitude,
    double? Longitude,
    IReadOnlyList<ResponderOffering> Offerings,
    string ContactName,
    string ContactPhone);

/// <summary>Why a candidate was ranked where it is. The portal translates the code.</summary>
public sealed record RankingReason(string Code, string? Value = null);

public sealed record RankedResponder(
    Guid OrganizationId,
    string Name,
    string Type,
    int Score,
    double? DistanceKm,
    bool CoversArea,
    ResponderOffering? Offering,
    string ContactName,
    string ContactPhone,
    IReadOnlyList<RankingReason> Reasons);

public sealed record CapabilityRoute(string Capability, IReadOnlyList<RankedResponder> Candidates);

public sealed record RoutingResult(Classification Classification, string Governorate, IReadOnlyList<CapabilityRoute> Routes);
