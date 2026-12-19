using Medaigency.Identity.Domain;
using Medaigency.SharedKernel;

namespace Medaigency.Identity.Application;

public sealed record TeamCommand(Guid OrganizationId, string? Name, string? Type, string? Area, Guid? LeaderId, TeamStatus Status = TeamStatus.Available)
{
    public TeamDetails Details => new(Name, Type, Area, LeaderId, Status);
}

public sealed record TeamDto(Guid Id, Guid OrganizationId, string Name, string Type, string Area, Guid? LeaderId, TeamStatus Status, int Members, DateTimeOffset ChangedAt);

/// <summary>
/// An organisation's field teams, kept by its admin (or the system admin) from the stakeholder workspace; the EOC
/// supervisor may look. Types and areas come from what BZU approved in the organisation's profile.
/// </summary>
public interface ITeamService
{
    Task<Result<IReadOnlyList<TeamDto>>> ListAsync(Guid organizationId, CancellationToken cancellationToken);

    Task<Result<TeamDto>> CreateAsync(TeamCommand command, CancellationToken cancellationToken);

    Task<Result<TeamDto>> UpdateAsync(Guid id, TeamCommand command, CancellationToken cancellationToken);

    /// <summary>Only an empty team is removed: members are moved or taken out first.</summary>
    Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken);
}

internal sealed class TeamService(
    OrganizationAccess access,
    IFieldTeamRepository teams,
    IUserProfileRepository members,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ITeamService
{
    public async Task<Result<IReadOnlyList<TeamDto>>> ListAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var organization = await access.AuthorizeAsync(organizationId, manage: false, cancellationToken);
        return organization.IsSuccess
            ? Result<IReadOnlyList<TeamDto>>.Success([.. (await teams.ListByOrganizationAsync(organizationId, cancellationToken)).Select(t => ToDto(t.Team, t.Members))])
            : Result<IReadOnlyList<TeamDto>>.Failure(organization.Error);
    }

    public async Task<Result<TeamDto>> CreateAsync(TeamCommand command, CancellationToken cancellationToken)
    {
        var organization = await ManageAsync(command, cancellationToken);
        if (!organization.IsSuccess)
        {
            return Result<TeamDto>.Failure(organization.Error);
        }

        var created = FieldTeam.Create(command.OrganizationId, command.Details, organization.Value.Scope, access.Subject, clock.GetUtcNow());
        if (!created.IsSuccess)
        {
            return Result<TeamDto>.Failure(created.Error);
        }

        teams.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<TeamDto>.Success(ToDto(created.Value, 0));
    }

    public async Task<Result<TeamDto>> UpdateAsync(Guid id, TeamCommand command, CancellationToken cancellationToken)
    {
        if (await teams.GetForUpdateAsync(id, cancellationToken) is not { } team || team.OrganizationId != command.OrganizationId)
        {
            return Result<TeamDto>.Failure(Error.NotFound);
        }

        var organization = await ManageAsync(command, cancellationToken);
        if (!organization.IsSuccess)
        {
            return Result<TeamDto>.Failure(organization.Error);
        }

        var updated = team.Update(command.Details, organization.Value.Scope, access.Subject, clock.GetUtcNow());
        if (!updated.IsSuccess)
        {
            return Result<TeamDto>.Failure(updated.Error);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        var count = (await teams.ListByOrganizationAsync(team.OrganizationId, cancellationToken)).FirstOrDefault(t => t.Team.Id == id).Members;
        return Result<TeamDto>.Success(ToDto(team, count));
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

        if (await members.AnyInTeamAsync(id, cancellationToken))
        {
            return Result.Failure(Error.Conflict("Move the team's members to another team first."));
        }

        teams.Remove(team);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <summary>The organisation, if the caller manages it, it is approved and the leader is one of its enabled members.</summary>
    private async Task<Result<OrganizationInfo>> ManageAsync(TeamCommand command, CancellationToken cancellationToken)
    {
        var organization = await access.AuthorizeAsync(command.OrganizationId, manage: true, cancellationToken);
        if (!organization.IsSuccess)
        {
            return organization;
        }

        if (!organization.Value.IsApproved)
        {
            return Result<OrganizationInfo>.Failure(Error.Conflict("Teams can be kept only in an approved organisation."));
        }

        if (command.LeaderId is { } leaderId)
        {
            var leader = await members.GetForUpdateAsync(leaderId, cancellationToken);
            if (leader is null || leader.IsDisabled || leader.OrganizationId != command.OrganizationId)
            {
                return Result<OrganizationInfo>.Failure(Error.Validation("The leader must be an active member of the organisation."));
            }
        }

        return organization;
    }

    private static TeamDto ToDto(FieldTeam team, int members) =>
        new(team.Id, team.OrganizationId, team.Name, team.Type, team.Area, team.LeaderId, team.Status, members, team.ChangedAt);
}
