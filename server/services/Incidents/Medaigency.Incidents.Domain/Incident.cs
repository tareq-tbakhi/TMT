using Medaigency.SharedKernel;

namespace Medaigency.Incidents.Domain;

public enum IncidentStatus
{
    Open,
    Active,
    Closed,
    Cancelled,
}

public enum Severity
{
    Low,
    Medium,
    High,
    Critical,
}

public enum AssignmentStatus
{
    Proposed,
    Requested,
}

/// <summary>What the router proposed: the classification and the ranked organisations, plus its full output as JSON for the record.</summary>
public sealed record RoutingDecision(
    string IncidentType,
    Severity Severity,
    double Confidence,
    bool NeedsReview,
    string Model,
    string Governorate,
    IReadOnlyList<ProposedResponder> Proposals,
    string Json)
{
    /// <summary>Degraded mode, like ST01 "Unscored": the router did not answer, so a coordinator triages by hand.</summary>
    public static RoutingDecision Unavailable(string governorate) =>
        new("unscored", Severity.High, 0, NeedsReview: true, "unavailable", governorate, [], "{}");
}

public sealed record ProposedResponder(Guid OrganizationId, string OrganizationName, string Capability, int Score, int Rank);

/// <summary>One organisation proposed or requested for one capability of an incident.</summary>
public sealed class Assignment
{
    private Assignment()
    {
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid OrganizationId { get; private set; }

    public string OrganizationName { get; private set; } = string.Empty;

    public string Capability { get; private set; } = string.Empty;

    public int Score { get; private set; }

    public int Rank { get; private set; }

    public AssignmentStatus Status { get; private set; }

    public string? RequestedBy { get; private set; }

    public DateTimeOffset? RequestedAt { get; private set; }

    internal static Assignment From(ProposedResponder proposal) => new()
    {
        OrganizationId = proposal.OrganizationId,
        OrganizationName = proposal.OrganizationName,
        Capability = proposal.Capability,
        Score = proposal.Score,
        Rank = proposal.Rank,
    };

    internal void Request(string actor, DateTimeOffset now)
    {
        Status = AssignmentStatus.Requested;
        RequestedBy = actor;
        RequestedAt = now;
    }
}

/// <summary>
/// The event being managed (incident plan): it groups the report, the router's classification and the organisations asked to respond.
/// For the demo: Open → Active (first organisation requested) → Closed, or Cancelled with a reason.
/// </summary>
public sealed class Incident : Entity
{
    public const int MaxTitleLength = 200;
    public const int MaxDescriptionLength = 2000;
    public const int MaxReasonLength = 500;

    private readonly List<Assignment> _assignments = [];

    private Incident()
    {
    }

    /// <summary>Readable number from a database sequence, shown as INC-000123.</summary>
    public long Number { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public double Latitude { get; private set; }

    public double Longitude { get; private set; }

    public string Governorate { get; private set; } = string.Empty;

    public string IncidentType { get; private set; } = string.Empty;

    public Severity Severity { get; private set; }

    public double Confidence { get; private set; }

    public bool NeedsReview { get; private set; }

    public string Model { get; private set; } = string.Empty;

    /// <summary>The router's full output, kept as JSON so the classification can be audited later.</summary>
    public string RoutingJson { get; private set; } = "{}";

    public IncidentStatus Status { get; private set; } = IncidentStatus.Open;

    public string ReportedBy { get; private set; } = string.Empty;

    public DateTimeOffset ReportedAt { get; private set; }

    public string? StatusReason { get; private set; }

    public string? DecidedBy { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public IReadOnlyList<Assignment> Assignments => _assignments;

    /// <summary>Checks a report before it is routed, so the router is not called for input that cannot be saved.</summary>
    public static Result Validate(string? title, string? description, double latitude, double longitude)
    {
        var cleanTitle = title?.Trim();
        var cleanDescription = description?.Trim();
        if (string.IsNullOrEmpty(cleanTitle) || cleanTitle.Length > MaxTitleLength || cleanTitle.Any(char.IsControl))
        {
            return Result.Failure(Error.Validation($"A title of up to {MaxTitleLength} characters is required."));
        }

        if (string.IsNullOrEmpty(cleanDescription) || cleanDescription.Length > MaxDescriptionLength
            || cleanDescription.Any(c => char.IsControl(c) && c is not '\n' and not '\r' and not '\t'))
        {
            return Result.Failure(Error.Validation($"A description of up to {MaxDescriptionLength} characters is required."));
        }

        return latitude is < 31.2 or > 32.6 || longitude is < 34.2 or > 35.6
            ? Result.Failure(Error.Validation("The location must be inside the West Bank or the Gaza Strip."))
            : Result.Success();
    }

    public static Result<Incident> Report(string title, string description, double latitude, double longitude, RoutingDecision routing, string actor, DateTimeOffset now)
    {
        var valid = Validate(title, description, latitude, longitude);
        if (!valid.IsSuccess)
        {
            return Result<Incident>.Failure(valid.Error!);
        }

        var incident = new Incident
        {
            Title = title.Trim(),
            Description = description.Trim(),
            Latitude = latitude,
            Longitude = longitude,
            Governorate = routing.Governorate,
            IncidentType = routing.IncidentType,
            Severity = routing.Severity,
            Confidence = routing.Confidence,
            NeedsReview = routing.NeedsReview,
            Model = routing.Model,
            RoutingJson = routing.Json,
            ReportedBy = actor,
            ReportedAt = now,
        };
        incident._assignments.AddRange(routing.Proposals.Select(Assignment.From));
        return Result<Incident>.Success(incident);
    }

    /// <summary>The coordinator confirms a proposal: the organisation is asked to respond, and the incident becomes Active.</summary>
    public Result RequestAssignment(Guid assignmentId, string actor, DateTimeOffset now)
    {
        if (Status is not (IncidentStatus.Open or IncidentStatus.Active))
        {
            return Result.Failure(Error.Conflict("Only an open or active incident can request organisations."));
        }

        if (_assignments.FirstOrDefault(a => a.Id == assignmentId) is not { } assignment)
        {
            return Result.Failure(Error.NotFound);
        }

        if (assignment.Status != AssignmentStatus.Proposed)
        {
            return Result.Failure(Error.Conflict("This organisation has already been requested."));
        }

        assignment.Request(actor, now);
        Status = IncidentStatus.Active;
        return Result.Success();
    }

    public Result Close(string actor, DateTimeOffset now) => Decide(IncidentStatus.Closed, actor, now, null);

    public Result Cancel(string reason, string actor, DateTimeOffset now)
    {
        var cleanReason = reason?.Trim();
        return string.IsNullOrEmpty(cleanReason) || cleanReason.Length > MaxReasonLength || cleanReason.Any(char.IsControl)
            ? Result.Failure(Error.Validation($"A reason of up to {MaxReasonLength} characters is required."))
            : Decide(IncidentStatus.Cancelled, actor, now, cleanReason);
    }

    private Result Decide(IncidentStatus to, string actor, DateTimeOffset now, string? reason)
    {
        if (Status is not (IncidentStatus.Open or IncidentStatus.Active))
        {
            return Result.Failure(Error.Conflict($"Only an open or active incident can become {to}."));
        }

        Status = to;
        StatusReason = reason;
        DecidedBy = actor;
        DecidedAt = now;
        return Result.Success();
    }
}
