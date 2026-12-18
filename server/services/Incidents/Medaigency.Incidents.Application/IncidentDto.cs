using Medaigency.Incidents.Domain;

namespace Medaigency.Incidents.Application;

public sealed record AssignmentDto(Guid Id, Guid OrganizationId, string OrganizationName, string Capability, int Score, int Rank, AssignmentStatus Status, DateTimeOffset? RequestedAt);

public sealed record IncidentDto(
    Guid Id,
    string Number,
    string Title,
    string Description,
    double Latitude,
    double Longitude,
    string Governorate,
    string IncidentType,
    Severity Severity,
    double Confidence,
    bool NeedsReview,
    string Model,
    IncidentStatus Status,
    DateTimeOffset ReportedAt,
    string? StatusReason,
    IReadOnlyList<AssignmentDto> Assignments);

/// <summary>The incident with the router's full output (JSON), for the detail view.</summary>
public sealed record IncidentDetailDto(IncidentDto Incident, string RoutingJson);

public static class IncidentMapping
{
    public static string FormatNumber(long number) => $"INC-{number:000000}";

    public static IncidentDto ToDto(this Incident incident) => new(
        incident.Id,
        FormatNumber(incident.Number),
        incident.Title,
        incident.Description,
        incident.Latitude,
        incident.Longitude,
        incident.Governorate,
        incident.IncidentType,
        incident.Severity,
        incident.Confidence,
        incident.NeedsReview,
        incident.Model,
        incident.Status,
        incident.ReportedAt,
        incident.StatusReason,
        [.. incident.Assignments.Select(a => new AssignmentDto(a.Id, a.OrganizationId, a.OrganizationName, a.Capability, a.Score, a.Rank, a.Status, a.RequestedAt))]);
}
