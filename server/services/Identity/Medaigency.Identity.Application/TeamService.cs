using Medaigency.Identity.Domain;
using Medaigency.SharedKernel;

namespace Medaigency.Identity.Application;

public sealed record TeamCommand(Guid OrganizationId, string? Name, string? Type, string? Area, Guid? LeaderId, TeamStatus Status = TeamStatus.Available)
{
    public TeamDetails Details => new(Name, Type, Area, LeaderId, Status);
}

public sealed record TeamDto(Guid Id, Guid OrganizationId, string Name, string Type, string Area, Guid? LeaderId, TeamStatus Status, int Members, DateTimeOffset ChangedAt);

/// <summary>
/// The organisation's teams with what bounds them: the governorates and team types BZU approved, and how many days
/// ahead an end-dated account may run. The screen offers exactly what the server checks against.
/// </summary>
public sealed record TeamListDto(IReadOnlyList<TeamDto> Teams, IReadOnlyList<string> Coverage, IReadOnlyList<string> TeamTypes, int AccessDays);

/// <summary>
/// An organisation's field teams, kept by its admin (or the system admin) from the stakeholder workspace; the EOC
/// supervisor may look. Types and areas come from what BZU approved in the organisation's profile. Member counts are
/// active members only: the people dispatch can count on.
/// </summary>
public interface ITeamService
{
    Task<Result<TeamListDto>> ListAsync(Guid organizationId, CancellationToken cancellationToken);

    Task<Result<TeamDto>> CreateAsync(TeamCommand command, CancellationToken cancellationToken);

    Task<Result<TeamDto>> UpdateAsync(Guid id, TeamCommand command, CancellationToken cancellationToken);

    /// <summary>Only a team with no active members is removed; disabled members left in it are taken out.</summary>
    Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken);
}

internal sealed class TeamService(
    OrganizationAccess access,
    IFieldTeamRepository teams,
    IUserProfileRepository members,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ITeamService
{
    public async Task<Result<TeamListDto>> ListAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var organization = await access.AuthorizeAsync(organizationId, manage: false, cancellationToken);
        if (!organization.IsSuccess)
        {
            return Result<TeamListDto>.Failure(organization.Error);
        }

        var list = await teams.ListByOrganizationAsync(organizationId, cancellationToken);
        return Result<TeamListDto>.Success(new TeamListDto(
            [.. list.Select(t => ToDto(t.Team, t.Members))], organization.Value.Coverage, organization.Value.FieldTeamTypes, organization.Value.AccessDays));
    }

    public async Task<Result<TeamDto>> CreateAsync(TeamCommand command, CancellationToken cancellationToken)
    {
        var organization = await ManageAsync(command.OrganizationId, cancellationToken);
        if (!organization.IsSuccess)
        {
            return Result<TeamDto>.Failure(organization.Error);
        }

        var now = clock.GetUtcNow();
        var created = FieldTeam.Create(command.OrganizationId, command.Details, organization.Value.Scope, access.Subject, now);
        if (!created.IsSuccess)
        {
            return Result<TeamDto>.Failure(created.Error);
        }

        var leader = await LeaderAsync(command, created.Value.Id, cancellationToken);
        if (!leader.IsSuccess)
        {
            return Result<TeamDto>.Failure(leader.Error);
        }

        teams.Add(created.Value);
        leader.Value?.JoinTeam(created.Value.Id, access.Subject, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<TeamDto>.Success(ToDto(created.Value, leader.Value is null ? 0 : 1));
    }

    public async Task<Result<TeamDto>> UpdateAsync(Guid id, TeamCommand command, CancellationToken cancellationToken)
    {
        if (await teams.GetForUpdateAsync(id, cancellationToken) is not { } team || team.OrganizationId != command.OrganizationId)
        {
            return Result<TeamDto>.Failure(Error.NotFound);
        }

        var organization = await ManageAsync(command.OrganizationId, cancellationToken);
        if (!organization.IsSuccess)
        {
            return Result<TeamDto>.Failure(organization.Error);
        }

        // An unchanged leader is not checked again, so a status change never fails on who leads the team.
        var leader = command.LeaderId == team.LeaderId ? Result<UserProfile?>.Success(null) : await LeaderAsync(command, id, cancellationToken);
        if (!leader.IsSuccess)
        {
            return Result<TeamDto>.Failure(leader.Error);
        }

        var now = clock.GetUtcNow();
        var updated = team.Update(command.Details, organization.Value.Scope, access.Subject, now);
        if (!updated.IsSuccess)
        {
            return Result<TeamDto>.Failure(updated.Error);
        }

        leader.Value?.JoinTeam(id, access.Subject, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<TeamDto>.Success(ToDto(team, await members.CountActiveInTeamAsync(id, cancellationToken)));
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await teams.GetForUpdateAsync(id, cancellationToken) is not { } team)
        {
            return Result.Failure(Error.NotFound);
        }

        var organization = await access.AuthorizeAsync(team.OrganizationId, manage: true, cancellationToken);
        if (!organization.IsSuccess)
        {
            return Result.Failure(organization.Error);
        }

        var inTeam = await members.ListInTeamAsync(id, cancellationToken);
        if (inTeam.Any(member => !member.IsDisabled))
        {
            return Result.Failure(Error.Conflict("Move the team's members to another team first."));
        }

        foreach (var member in inTeam)
        {
            member.LeaveTeam();
        }

        teams.Remove(team);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <summary>The organisation, if the caller manages it and it is approved.</summary>
    private async Task<Result<OrganizationInfo>> ManageAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var organization = await access.AuthorizeAsync(organizationId, manage: true, cancellationToken);
        return !organization.IsSuccess || organization.Value.IsApproved ? organization
            : Result<OrganizationInfo>.Failure(Error.Conflict("Teams can be kept only in an approved organisation."));
    }

    /// <summary>
    /// A new leader must be an active member of the organisation, already in this team or in none; one in no team
    /// joins it, so the leader always counts among the team's members. Null value: no leader to place.
    /// </summary>
    private async Task<Result<UserProfile?>> LeaderAsync(TeamCommand command, Guid teamId, CancellationToken cancellationToken)
    {
        if (command.LeaderId is not { } leaderId)
        {
            return Result<UserProfile?>.Success(null);
        }

        var leader = await members.GetForUpdateAsync(leaderId, cancellationToken);
        if (leader is null || leader.IsDisabled || leader.OrganizationId != command.OrganizationId)
        {
            return Result<UserProfile?>.Failure(Error.Validation("The leader must be an active member of the organisation."));
        }

        return leader.TeamId is null ? Result<UserProfile?>.Success(leader)
            : leader.TeamId == teamId ? Result<UserProfile?>.Success(null)
            : Result<UserProfile?>.Failure(Error.Validation("The leader must be a member of this team or of no team yet."));
    }

    private static TeamDto ToDto(FieldTeam team, int members) =>
        new(team.Id, team.OrganizationId, team.Name, team.Type, team.Area, team.LeaderId, team.Status, members, team.ChangedAt);
}
