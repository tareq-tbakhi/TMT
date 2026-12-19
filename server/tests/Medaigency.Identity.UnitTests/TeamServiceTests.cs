using Medaigency.Identity.Application;
using Medaigency.Identity.Domain;
using Medaigency.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Medaigency.Identity.UnitTests;

public sealed class TeamServiceTests
{
    private static readonly Guid Relief = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();

    private readonly FakeProfiles _profiles = new();
    private readonly FakeDirectory _directory = new();
    private readonly FakeIdentityProvider _keycloak = new();
    private readonly FakeTeams _teams = new();

    public TeamServiceTests()
    {
        _directory.Items[Relief] = new(Relief, "Relief NGO", "Ngo", "Approved", [], ["Food"], true, 50, ["hebron", "bethlehem"], ["distribution-team", "volunteer-team"], 0);
        _directory.Items[Other] = new(Other, "Other NGO", "Ngo", "Approved", [], ["Food"], true, 50, ["gaza"], ["distribution-team"], 0);
        _profiles.Add(UserProfile.Create("org-admin-1", Relief, "admin@relief.ps", "Org", "Admin", new MemberDetails(RoleTemplates.OrgAdmin, null, null, null, null), "system", Now));
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DateTimeOffset Now => DateTimeOffset.UtcNow;

    [Fact]
    public async Task An_org_admin_keeps_teams_of_the_types_and_governorates_BZU_approved()
    {
        var good = await Service(OrgAdmin).CreateAsync(new(Relief, "Hebron distribution", "distribution-team", "hebron", null), Ct);
        var wrongType = await Service(OrgAdmin).CreateAsync(new(Relief, "Rescue", "rescue-team", "hebron", null), Ct);
        var wrongArea = await Service(OrgAdmin).CreateAsync(new(Relief, "Gaza", "distribution-team", "gaza", null), Ct);
        var otherOrganisation = await Service(OrgAdmin).CreateAsync(new(Other, "Gaza", "distribution-team", "gaza", null), Ct);

        Assert.True(good.IsSuccess);
        Assert.Equal(Error.ValidationCode, wrongType.Error?.Code);
        Assert.Equal(Error.ValidationCode, wrongArea.Error?.Code);
        Assert.Equal(Error.NotFound, otherOrganisation.Error);
    }

    [Fact]
    public async Task The_leader_is_an_active_member_of_the_same_organisation()
    {
        var outsider = UserProfile.Create("x-1", Other, "x@other.ps", "X", "Y", new MemberDetails("volunteer", null, null, null, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(10)), "system", Now);
        _profiles.Add(outsider);

        var result = await Service(OrgAdmin).CreateAsync(new(Relief, "Team", "distribution-team", "hebron", outsider.Id), Ct);

        Assert.Equal(Error.ValidationCode, result.Error?.Code);
    }

    [Fact]
    public async Task A_team_with_members_is_not_removed_and_the_eoc_only_looks()
    {
        var team = (await Service(OrgAdmin).CreateAsync(new(Relief, "Team", "distribution-team", "hebron", null), Ct)).Value!;
        _profiles.Add(UserProfile.Create("m-1", Relief, "m@relief.ps", "M", "N", new MemberDetails("shelter-focal-point", team.Id, null, null, null), "system", Now));

        Assert.Equal(Error.ConflictCode, (await Service(OrgAdmin).DeleteAsync(team.Id, Ct)).Error?.Code);
        Assert.True((await Service(EocSupervisor).ListAsync(Relief, Ct)).IsSuccess);
        Assert.Equal(Error.NotFound, (await Service(EocSupervisor).CreateAsync(new(Relief, "T", "distribution-team", "hebron", null), Ct)).Error);
    }

    [Fact]
    public async Task A_leader_joins_the_team_and_must_not_lead_from_another_one()
    {
        var free = Member("m-1", null);
        var team = (await Service(OrgAdmin).CreateAsync(new(Relief, "Team A", "distribution-team", "hebron", free.Id), Ct)).Value!;
        var inA = Member("m-2", team.Id);

        var other = await Service(OrgAdmin).CreateAsync(new(Relief, "Team B", "distribution-team", "hebron", inA.Id), Ct);

        Assert.Equal(team.Id, free.TeamId);
        Assert.Equal(1, team.Members);
        Assert.Equal(Error.ValidationCode, other.Error?.Code);
    }

    [Fact]
    public async Task Status_changes_go_through_after_bzu_narrows_the_scope()
    {
        var team = (await Service(OrgAdmin).CreateAsync(new(Relief, "Team", "volunteer-team", "bethlehem", null), Ct)).Value!;
        _directory.Items[Relief] = _directory.Items[Relief] with { Coverage = ["hebron"], FieldTeamTypes = ["distribution-team"] };

        var deployed = await Service(OrgAdmin).UpdateAsync(team.Id, new(Relief, "Team", "volunteer-team", "bethlehem", null, TeamStatus.Deployed), Ct);
        var moved = await Service(OrgAdmin).UpdateAsync(team.Id, new(Relief, "Team", "volunteer-team", "jenin", null, TeamStatus.Deployed), Ct);

        Assert.Equal(TeamStatus.Deployed, deployed.Value?.Status);
        Assert.Equal(Error.ValidationCode, moved.Error?.Code);
    }

    [Fact]
    public async Task Only_active_members_count_and_a_team_of_disabled_members_can_be_removed()
    {
        var team = (await Service(OrgAdmin).CreateAsync(new(Relief, "Team", "distribution-team", "hebron", null), Ct)).Value!;
        var left = Member("m-1", team.Id);
        left.SetDisabled(true, "org-admin-1", Now);

        var listed = await Service(OrgAdmin).ListAsync(Relief, Ct);
        var removed = await Service(OrgAdmin).DeleteAsync(team.Id, Ct);

        Assert.Equal(["hebron", "bethlehem"], listed.Value?.Coverage);
        Assert.Equal(UserProfile.MaxAccessDays, listed.Value?.AccessDays);
        Assert.True(removed.IsSuccess);
        Assert.Null(left.TeamId);
        Assert.Empty(_teams.Items);
    }

    [Fact]
    public async Task Another_organisations_team_reads_as_not_found()
    {
        var theirs = FieldTeam.Create(Other, new("Gaza", "distribution-team", "gaza", null, TeamStatus.Available), new(["gaza"], ["distribution-team"]), "x", Now).Value!;
        _teams.Add(theirs);

        Assert.Equal(Error.NotFound, (await Service(OrgAdmin).UpdateAsync(theirs.Id, new(Relief, "Mine now", "distribution-team", "hebron", null), Ct)).Error);
        Assert.Equal(Error.NotFound, (await Service(OrgAdmin).UpdateAsync(theirs.Id, new(Other, "Mine now", "distribution-team", "gaza", null), Ct)).Error);
        Assert.Equal(Error.NotFound, (await Service(OrgAdmin).DeleteAsync(theirs.Id, Ct)).Error);
        Assert.Equal("Gaza", theirs.Name);
    }

    private UserProfile Member(string subject, Guid? teamId)
    {
        var member = UserProfile.Create(subject, Relief, $"{subject}@relief.ps", "M", "N", new MemberDetails("shelter-focal-point", teamId, null, null, null), "system", Now);
        _profiles.Add(member);
        return member;
    }

    private static FakeUser OrgAdmin => new("org-admin-1", RoleTemplates.OrgAdmin);

    private static FakeUser EocSupervisor => new("eoc-1", "eoc-supervisor");

    private ITeamService Service(FakeUser user) =>
        new ServiceCollection()
            .AddIdentityApplication()
            .AddSingleton<ICurrentUser>(user)
            .AddSingleton<IUserProfileRepository>(_profiles)
            .AddSingleton<IUnitOfWork>(_profiles)
            .AddSingleton<IOrganizationDirectory>(_directory)
            .AddSingleton<IIdentityProvider>(_keycloak)
            .AddSingleton<IFieldTeamRepository>(_teams)
            .BuildServiceProvider()
            .GetRequiredService<ITeamService>();
}
