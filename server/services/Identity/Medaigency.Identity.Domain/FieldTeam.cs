using Medaigency.SharedKernel;

namespace Medaigency.Identity.Domain;

public enum TeamStatus
{
    Available,
    Deployed,
    OffDuty,
}

/// <summary>
/// A team an organisation runs in the field: its type (one the organisation declared), the governorate it is based in,
/// its leader and whether it can be sent now. Members point to their team.
/// </summary>
public sealed class FieldTeam : Entity
{
    public const int MaxNameLength = 100;

    private FieldTeam()
    {
    }

    public Guid OrganizationId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>A TeamType lookup code.</summary>
    public string Type { get; private set; } = string.Empty;

    /// <summary>A governorate code from the organisation's coverage.</summary>
    public string Area { get; private set; } = string.Empty;

    public Guid? LeaderId { get; private set; }

    public TeamStatus Status { get; private set; }

    public string ChangedBy { get; private set; } = string.Empty;

    public DateTimeOffset ChangedAt { get; private set; }

    /// <summary>Checks name, type and area against what the organisation declared.</summary>
    public static Result<FieldTeam> Create(Guid organizationId, TeamDetails details, OrganizationScope scope, string actor, DateTimeOffset now)
    {
        var team = new FieldTeam { OrganizationId = organizationId };
        var applied = team.Apply(details, scope, actor, now);
        return applied.IsSuccess ? Result<FieldTeam>.Success(team) : Result<FieldTeam>.Failure(applied.Error);
    }

    public Result Update(TeamDetails details, OrganizationScope scope, string actor, DateTimeOffset now) => Apply(details, scope, actor, now);

    /// <summary>The leader was disabled or their account ended: the team has no leader until one is chosen.</summary>
    public void ClearLeader(string actor, DateTimeOffset now)
    {
        LeaderId = null;
        ChangedBy = actor;
        ChangedAt = now;
    }

    /// <summary>
    /// Type and area are checked against the organisation's scope only when they change, so a team whose type or
    /// governorate BZU later removed can still be marked deployed or off duty.
    /// </summary>
    private Result Apply(TeamDetails details, OrganizationScope scope, string actor, DateTimeOffset now)
    {
        var name = details.Name?.Trim();
        if (name is not { Length: > 0 and <= MaxNameLength } || name.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format))
        {
            return Result.Failure(Error.Validation($"A team name of up to {MaxNameLength} characters is required."));
        }

        if (details.Type is null || (details.Type != Type && !scope.TeamTypes.Contains(details.Type)))
        {
            return Result.Failure(Error.Validation("The team type must be one the organisation declared for its field work."));
        }

        if (details.Area is null || (details.Area != Area && !scope.Coverage.Contains(details.Area)))
        {
            return Result.Failure(Error.Validation("The team must be based in a governorate the organisation covers."));
        }

        if (!Enum.IsDefined(details.Status))
        {
            return Result.Failure(Error.Validation("Unknown team status."));
        }

        Name = name;
        Type = details.Type;
        Area = details.Area;
        LeaderId = details.LeaderId;
        Status = details.Status;
        ChangedBy = actor;
        ChangedAt = now;
        return Result.Success();
    }
}

public sealed record TeamDetails(string? Name, string? Type, string? Area, Guid? LeaderId, TeamStatus Status);

/// <summary>What the organisation declared that bounds its teams: the governorates it covers and its field team types.</summary>
public sealed record OrganizationScope(IReadOnlyCollection<string> Coverage, IReadOnlyCollection<string> TeamTypes);
