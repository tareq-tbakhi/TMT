using Medaigency.Identity.Application;
using Medaigency.Identity.Domain;
using Medaigency.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Medaigency.Identity.UnitTests;

public sealed class MemberServiceTests
{
    private static readonly Guid Ministry = Guid.NewGuid();
    private static readonly Guid Directorate = Guid.NewGuid();
    private static readonly Guid OtherAgency = Guid.NewGuid();
    private static readonly Guid PendingNgo = Guid.NewGuid();

    private readonly FakeProfiles _profiles = new();
    private readonly FakeDirectory _directory = new();
    private readonly FakeIdentityProvider _keycloak = new();
    private readonly FakeTeams _teams = new();

    public MemberServiceTests()
    {
        _directory.Items[Ministry] = new(Ministry, "Ministry of Health", "Ministry", "Approved", [], [], true, 10);
        _directory.Items[Directorate] = new(Directorate, "Nablus Health Directorate", "Agency", "Approved", [Ministry], ["MedicalEmergency"], true, 10);
        _directory.Items[OtherAgency] = new(OtherAgency, "Civil Defence", "Agency", "Approved", [], ["FireAndRescue"], true, 10);
        _directory.Items[PendingNgo] = new(PendingNgo, "New NGO", "Ngo", "Pending", [], ["Shelter"], false, 10);
        _profiles.Add(UserProfile.Create("org-admin-1", Ministry, "admin@moh.ps", "Org", "Admin", new MemberDetails(RoleTemplates.OrgAdmin, null, null, null, null), "system", DateTimeOffset.UnixEpoch));
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_system_admin_appoints_an_org_admin_with_a_one_time_password()
    {
        var result = await Service(SystemAdmin).AddAsync(new(OtherAgency, " Lead@CD.ps ", "Lina", "Saleh", RoleTemplates.OrgAdmin), Ct);

        Assert.True(result.IsSuccess);
        Assert.Equal("lead@cd.ps", result.Value.Member.Email);
        Assert.Equal(16, result.Value.TemporaryPassword.Length);
        Assert.Equal(RoleTemplates.OrgAdmin, Assert.Single(_keycloak.Created).Role);
        Assert.Equal(1, _profiles.Saves);
    }

    [Fact]
    public async Task An_org_admin_adds_users_to_their_own_organisation_and_its_units()
    {
        var own = await Service(OrgAdmin).AddAsync(new(Ministry, "dm@moh.ps", "Dina", "Masri", "decision-maker"), Ct);
        var unit = await Service(OrgAdmin).AddAsync(new(Directorate, "cc@moh.ps", "Sami", "Odeh", "crisis-coordinator"), Ct);

        Assert.True(own.IsSuccess);
        Assert.True(unit.IsSuccess);
    }

    [Fact]
    public async Task An_org_admin_cannot_see_or_touch_another_organisation()
    {
        var list = await Service(OrgAdmin).ListAsync(OtherAgency, Ct);
        var add = await Service(OrgAdmin).AddAsync(new(OtherAgency, "x@cd.ps", "X", "Y", "civil-defence-officer"), Ct);

        Assert.Equal(Error.NotFound, list.Error);
        Assert.Equal(Error.NotFound, add.Error);
        Assert.Empty(_keycloak.Created);
    }

    [Fact]
    public async Task An_org_admin_cannot_make_another_org_admin_or_give_a_platform_role()
    {
        var admin = await Service(OrgAdmin).AddAsync(new(Ministry, "a2@moh.ps", "A", "B", RoleTemplates.OrgAdmin), Ct);
        var platform = await Service(OrgAdmin).AddAsync(new(Ministry, "s@moh.ps", "A", "B", "system-admin"), Ct);
        var roles = await Service(OrgAdmin).AssignableRolesAsync(Ministry, Ct);

        Assert.Equal(Error.ValidationCode, admin.Error?.Code);
        Assert.Equal(Error.ValidationCode, platform.Error?.Code);
        Assert.DoesNotContain(RoleTemplates.OrgAdmin, roles.Value!);
        Assert.Empty(_keycloak.Created);
    }

    [Fact]
    public async Task A_role_outside_the_organisation_type_is_refused()
    {
        var result = await Service(SystemAdmin).AddAsync(new(Ministry, "h@moh.ps", "A", "B", "hospital-coordinator"), Ct);

        Assert.Equal(Error.ValidationCode, result.Error?.Code);
    }

    [Fact]
    public async Task Users_cannot_be_added_to_an_organisation_that_is_not_approved()
    {
        var result = await Service(SystemAdmin).AddAsync(new(PendingNgo, "v@ngo.ps", "A", "B", "shelter-focal-point"), Ct);

        Assert.Equal(Error.ConflictCode, result.Error?.Code);
        Assert.Empty(_keycloak.Created);
    }

    [Fact]
    public async Task The_eoc_supervisor_can_look_but_not_add()
    {
        var list = await Service(EocSupervisor).ListAsync(Ministry, Ct);
        var add = await Service(EocSupervisor).AddAsync(new(Ministry, "dm@moh.ps", "A", "B", "decision-maker"), Ct);

        Assert.True(list.IsSuccess);
        Assert.Equal(Error.NotFound, add.Error);
    }

    [Fact]
    public async Task A_staff_member_without_an_admin_role_sees_nothing()
    {
        var result = await Service(new FakeUser("cc-1", "crisis-coordinator")).ListAsync(Ministry, Ct);

        Assert.Equal(Error.NotFound, result.Error);
    }

    [Fact]
    public async Task A_disabled_org_admin_loses_their_powers()
    {
        var me = _profiles.Items[0];
        Assert.True(me.SetDisabled(true, "system", DateTimeOffset.UnixEpoch).IsSuccess);

        var result = await Service(OrgAdmin).ListAsync(Ministry, Ct);

        Assert.Equal(Error.NotFound, result.Error);
    }

    [Fact]
    public async Task A_taken_email_is_refused_before_keycloak_is_called()
    {
        var result = await Service(SystemAdmin).AddAsync(new(Ministry, "ADMIN@moh.ps", "A", "B", "decision-maker"), Ct);

        Assert.Equal(Error.ConflictCode, result.Error?.Code);
        Assert.Empty(_keycloak.Created);
    }

    [Theory]
    [InlineData("not-an-email", "A", "B")]
    [InlineData("Name <a@b.ps>", "A", "B")]
    [InlineData("a@b.ps", "", "B")]
    [InlineData("a@b.ps", "A\u202E", "B")]
    [InlineData("a\u202Eb@moh.ps", "A", "B")]
    [InlineData("\u0430dmin@moh.ps", "A", "B")]
    [InlineData("\"a b\"@moh.ps", "A", "B")]
    public async Task Bad_input_is_refused(string email, string first, string last)
    {
        var result = await Service(SystemAdmin).AddAsync(new(Ministry, email, first, last, "decision-maker"), Ct);

        Assert.Equal(Error.ValidationCode, result.Error?.Code);
        Assert.Equal(0, _directory.Calls);
    }

    [Fact]
    public async Task When_the_membership_cannot_be_saved_the_keycloak_account_is_removed()
    {
        _profiles.FailSave = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Service(SystemAdmin).AddAsync(new(Ministry, "dm@moh.ps", "A", "B", "decision-maker"), Ct));

        Assert.Equal(["kc-1"], _keycloak.Deleted);
    }

    [Fact]
    public async Task An_org_admin_disables_a_member_and_their_sessions_end()
    {
        var added = await Service(SystemAdmin).AddAsync(new(Directorate, "cc@moh.ps", "Sami", "Odeh", "crisis-coordinator"), Ct);

        var result = await Service(OrgAdmin).SetDisabledAsync(added.Value!.Member.Id, disabled: true, Ct);

        Assert.True(result.IsSuccess);
        Assert.Equal(("kc-1", false), Assert.Single(_keycloak.Toggled));
        Assert.True(_profiles.Items[1].IsDisabled);
    }

    [Fact]
    public async Task Only_the_system_admin_disables_an_org_admin()
    {
        var peer = UserProfile.Create("org-admin-2", Ministry, "admin2@moh.ps", "Peer", "Admin", new MemberDetails(RoleTemplates.OrgAdmin, null, null, null, null), "system", DateTimeOffset.UnixEpoch);
        _profiles.Add(peer);

        var byPeer = await Service(OrgAdmin).SetDisabledAsync(peer.Id, disabled: true, Ct);
        var bySystem = await Service(SystemAdmin).SetDisabledAsync(peer.Id, disabled: true, Ct);

        Assert.Equal(Error.ConflictCode, byPeer.Error?.Code);
        Assert.True(bySystem.IsSuccess);
    }

    [Fact]
    public async Task No_more_users_than_BZU_allows()
    {
        _directory.Items[OtherAgency] = _directory.Items[OtherAgency] with { MaxUsers = 1 };
        await Service(SystemAdmin).AddAsync(new(OtherAgency, "one@cd.ps", "A", "B", "crisis-coordinator"), Ct);

        var second = await Service(SystemAdmin).AddAsync(new(OtherAgency, "two@cd.ps", "A", "B", "crisis-coordinator"), Ct);

        Assert.Equal(Error.ConflictCode, second.Error?.Code);
        Assert.Single(_keycloak.Created);
    }

    [Fact]
    public async Task A_suspended_parent_freezes_its_admin_over_the_units_below()
    {
        _directory.Items[Ministry] = _directory.Items[Ministry] with { Status = "Suspended", ChainApproved = false };
        _directory.Items[Directorate] = _directory.Items[Directorate] with { ChainApproved = false };

        var result = await Service(OrgAdmin).AddAsync(new(Directorate, "cc@moh.ps", "Sami", "Odeh", "crisis-coordinator"), Ct);

        Assert.Equal(Error.NotFound, result.Error);
        Assert.Empty(_keycloak.Created);
    }

    [Fact]
    public async Task An_org_admin_cannot_disable_a_platform_user_in_their_organisation()
    {
        var supervisor = UserProfile.Create("eoc-9", Ministry, "eoc@moh.ps", "Eoc", "Lead", new MemberDetails("eoc-supervisor", null, null, null, null), "system", DateTimeOffset.UnixEpoch);
        _profiles.Add(supervisor);

        var result = await Service(OrgAdmin).SetDisabledAsync(supervisor.Id, disabled: true, Ct);

        Assert.Equal(Error.ConflictCode, result.Error?.Code);
        Assert.Empty(_keycloak.Toggled);
    }

    [Fact]
    public async Task Nobody_disables_their_own_account()
    {
        var self = UserProfile.Create("sys-1", Ministry, "sys@moh.ps", "Sys", "Admin", new MemberDetails("decision-maker", null, null, null, null), "system", DateTimeOffset.UnixEpoch);
        _profiles.Add(self);

        var result = await Service(SystemAdmin).SetDisabledAsync(self.Id, disabled: true, Ct);

        Assert.Equal(Error.ConflictCode, result.Error?.Code);
        Assert.Empty(_keycloak.Toggled);
    }

    [Fact]
    public async Task An_org_admin_changes_a_members_role_team_and_skills_and_keycloak_follows()
    {
        var team = FieldTeam.Create(Directorate, new("Ambulance 1", "ambulance-crew", "nablus", null, TeamStatus.Available), new(["nablus"], ["ambulance-crew"]), "x", Now).Value!;
        _teams.Add(team);
        var added = await Service(SystemAdmin).AddAsync(new(Directorate, "cc@moh.ps", "Sami", "Odeh", "crisis-coordinator"), Ct);

        var result = await Service(OrgAdmin).UpdateAsync(added.Value!.Member.Id, new("response-crew", team.Id, ["paramedic"], "+970 59 000 0000", null), Ct);

        Assert.True(result.IsSuccess);
        Assert.Equal(("kc-1", "crisis-coordinator", "response-crew"), Assert.Single(_keycloak.RoleChanges));
        Assert.Equal(team.Id, result.Value.TeamId);
        Assert.Equal(["paramedic"], result.Value.Skills);
    }

    [Fact]
    public async Task Role_and_details_changes_are_checked_like_new_members()
    {
        var other = FieldTeam.Create(OtherAgency, new("Engine 1", "fire-crew", "hebron", null, TeamStatus.Available), new(["hebron"], ["fire-crew"]), "x", Now).Value!;
        _teams.Add(other);
        var added = await Service(SystemAdmin).AddAsync(new(Directorate, "cc@moh.ps", "Sami", "Odeh", "crisis-coordinator"), Ct);
        var id = added.Value!.Member.Id;

        Assert.Equal(Error.ValidationCode, (await Service(OrgAdmin).UpdateAsync(id, new(RoleTemplates.OrgAdmin, null, null, null, null), Ct)).Error?.Code);
        Assert.Equal(Error.ValidationCode, (await Service(OrgAdmin).UpdateAsync(id, new("crisis-coordinator", other.Id, null, null, null), Ct)).Error?.Code);
        Assert.Equal(Error.ValidationCode, (await Service(OrgAdmin).UpdateAsync(id, new("crisis-coordinator", null, ["juggler"], null, null), Ct)).Error?.Code);
        Assert.Equal(Error.ValidationCode, (await Service(OrgAdmin).UpdateAsync(id, new("crisis-coordinator", null, null, "call me", null), Ct)).Error?.Code);
        _directory.Skills = null;
        Assert.Equal(Error.ConflictCode, (await Service(OrgAdmin).UpdateAsync(id, new("crisis-coordinator", null, ["driver"], null, null), Ct)).Error?.Code);
        Assert.Empty(_keycloak.RoleChanges);
    }

    [Fact]
    public async Task Volunteers_need_an_end_date_and_cannot_be_enabled_after_it()
    {
        _directory.Items[PendingNgo] = _directory.Items[PendingNgo] with { Status = "Approved", ChainApproved = true };
        var without = await Service(SystemAdmin).AddAsync(new(PendingNgo, "v1@ngo.ps", "A", "B", RoleTemplates.Volunteer), Ct);
        var tooLate = await Service(SystemAdmin).AddAsync(new(PendingNgo, "v2@ngo.ps", "A", "B", RoleTemplates.Volunteer, AccessUntil: Today.AddDays(400)), Ct);
        var good = await Service(SystemAdmin).AddAsync(new(PendingNgo, "v3@ngo.ps", "A", "B", RoleTemplates.Volunteer, AccessUntil: Today.AddDays(30)), Ct);

        Assert.Equal(Error.ValidationCode, without.Error?.Code);
        Assert.Equal(Error.ValidationCode, tooLate.Error?.Code);
        Assert.True(good.IsSuccess);

        var member = _profiles.Items.Single(p => p.Email == "v3@ngo.ps");
        member.Expire(Now.AddDays(31));
        Assert.Equal(Error.ConflictCode, member.SetDisabled(false, "sys-1", Now.AddDays(31)).Error?.Code);
    }

    [Fact]
    public async Task A_reset_gives_a_new_one_time_password_but_not_to_yourself_or_a_peer_admin()
    {
        var added = await Service(SystemAdmin).AddAsync(new(Directorate, "cc@moh.ps", "Sami", "Odeh", "crisis-coordinator"), Ct);
        var peer = UserProfile.Create("org-admin-2", Ministry, "admin2@moh.ps", "Peer", "Admin", new MemberDetails(RoleTemplates.OrgAdmin, null, null, null, null), "system", DateTimeOffset.UnixEpoch);
        _profiles.Add(peer);

        var reset = await Service(OrgAdmin).ResetSignInAsync(added.Value!.Member.Id, Ct);
        var self = await Service(OrgAdmin).ResetSignInAsync(_profiles.Items[0].Id, Ct);
        var byPeer = await Service(OrgAdmin).ResetSignInAsync(peer.Id, Ct);

        Assert.Equal(16, reset.Value?.TemporaryPassword.Length);
        Assert.Equal(["kc-1"], _keycloak.Resets);
        Assert.Equal(Error.ConflictCode, self.Error?.Code);
        Assert.Equal(Error.ConflictCode, byPeer.Error?.Code);
    }

    private static DateTimeOffset Now => DateTimeOffset.UtcNow;

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static FakeUser SystemAdmin => new("sys-1", "system-admin");

    private static FakeUser OrgAdmin => new("org-admin-1", RoleTemplates.OrgAdmin);

    private static FakeUser EocSupervisor => new("eoc-1", "eoc-supervisor");

    private IMemberService Service(FakeUser user) =>
        new ServiceCollection()
            .AddIdentityApplication()
            .AddSingleton<ICurrentUser>(user)
            .AddSingleton<IUserProfileRepository>(_profiles)
            .AddSingleton<IUnitOfWork>(_profiles)
            .AddSingleton<IOrganizationDirectory>(_directory)
            .AddSingleton<IIdentityProvider>(_keycloak)
            .AddSingleton<IFieldTeamRepository>(_teams)
            .BuildServiceProvider()
            .GetRequiredService<IMemberService>();
}
