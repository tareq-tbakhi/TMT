using Microsoft.EntityFrameworkCore;
using Medaigency.Identity.Application;
using Medaigency.Identity.Domain;
using Medaigency.Identity.Infrastructure;
using Medaigency.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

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
        _directory.Items[Relief] = new(Relief, "Relief NGO", "Ngo", "Approved", [], ["Food"], true, 50, ["hebron", "bethlehem"], ["distribution-team", "volunteer-team"]);
        _directory.Items[Other] = new(Other, "Other NGO", "Ngo", "Approved", [], ["Food"], true, 50, ["gaza"], ["distribution-team"]);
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
    public async Task The_expiry_job_disables_accounts_after_their_end_date()
    {
        var volunteer = UserProfile.Create("v-1", Relief, "v@relief.ps", "V", "W", new MemberDetails("volunteer", null, null, null, DateOnly.FromDateTime(DateTime.UtcNow)), "system", Now);
        _profiles.Add(volunteer);
        var provider = new ServiceCollection()
            .AddSingleton<IUserProfileRepository>(_profiles)
            .AddSingleton<IUnitOfWork>(_profiles)
            .AddSingleton<IIdentityProvider>(_keycloak)
            .BuildServiceProvider();
        var tomorrow = new ShiftedClock(TimeSpan.FromDays(1));

        var disabled = await new AccountExpiryJob(provider.GetRequiredService<IServiceScopeFactory>(), tomorrow, NullLogger<AccountExpiryJob>.Instance).RunOnceAsync(Ct);

        Assert.Equal(1, disabled);
        Assert.Equal(("v-1", false), Assert.Single(_keycloak.Toggled));
        Assert.True(volunteer.IsDisabled);
        Assert.Equal(UserProfile.ExpiryActor, volunteer.ChangedBy);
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

    private sealed class ShiftedClock(TimeSpan shift) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + shift;
    }
}

public sealed class IdentitySchemaTests
{
    [Fact]
    public void The_migrations_match_the_model()
    {
        using var db = new IdentityServiceDbContext(new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<IdentityServiceDbContext>().UseNpgsql("Host=unused").Options);

        Assert.False(Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.HasPendingModelChanges(db.Database));
    }
}
