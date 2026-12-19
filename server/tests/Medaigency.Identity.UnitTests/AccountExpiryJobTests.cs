using Medaigency.Identity.Application;
using Medaigency.Identity.Domain;
using Medaigency.Identity.Infrastructure;
using Medaigency.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Medaigency.Identity.UnitTests;

public sealed class AccountExpiryJobTests
{
    private static readonly Guid Relief = Guid.NewGuid();

    private readonly FakeProfiles _profiles = new();
    private readonly FakeIdentityProvider _keycloak = new();
    private readonly FakeTeams _teams = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DateTimeOffset Now => DateTimeOffset.UtcNow;

    [Fact]
    public async Task Accounts_are_disabled_the_day_after_their_end_date_and_leave_the_teams_they_lead()
    {
        var volunteer = Volunteer("v-1", DateOnly.FromDateTime(DateTime.UtcNow));
        var team = FieldTeam.Create(Relief, new("Team", "distribution-team", "hebron", volunteer.Id, TeamStatus.Deployed), new(["hebron"], ["distribution-team"]), "x", Now).Value!;
        _teams.Add(team);

        Assert.Equal(0, await Job(TimeSpan.Zero).RunOnceAsync(Ct));
        var disabled = await Job(TimeSpan.FromDays(1)).RunOnceAsync(Ct);

        Assert.Equal(1, disabled);
        Assert.Equal(("v-1", false), Assert.Single(_keycloak.Toggled));
        Assert.True(volunteer.IsDisabled);
        Assert.Equal(UserProfile.ExpiryActor, volunteer.ChangedBy);
        Assert.Null(team.LeaderId);
    }

    [Fact]
    public async Task One_account_failing_does_not_hold_up_the_others_even_past_a_full_batch()
    {
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
        var failing = Enumerable.Range(0, AccountExpiryJob.BatchSize).Select(i => Volunteer($"bad-{i}", yesterday)).ToList();
        foreach (var member in failing)
        {
            _keycloak.FailFor.Add(member.Subject);
        }

        var good = Volunteer("good", yesterday);

        Assert.Equal(1, await Job(TimeSpan.Zero).RunOnceAsync(Ct));
        Assert.True(good.IsDisabled);
        Assert.All(failing, member => Assert.False(member.IsDisabled));
    }

    private UserProfile Volunteer(string subject, DateOnly until)
    {
        // Created with a valid end date, then aged by the clock the job is given.
        var member = UserProfile.Create(subject, Relief, $"{subject}@relief.ps", "V", "W", new MemberDetails(RoleTemplates.Volunteer, null, null, null, until),
            "system", until.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        _profiles.Add(member);
        return member;
    }

    private AccountExpiryJob Job(TimeSpan shift)
    {
        var provider = new ServiceCollection()
            .AddSingleton<IUserProfileRepository>(_profiles)
            .AddSingleton<IUnitOfWork>(_profiles)
            .AddSingleton<IIdentityProvider>(_keycloak)
            .AddSingleton<IFieldTeamRepository>(_teams)
            .BuildServiceProvider();
        return new AccountExpiryJob(provider.GetRequiredService<IServiceScopeFactory>(), new ShiftedClock(shift), NullLogger<AccountExpiryJob>.Instance);
    }

    private sealed class ShiftedClock(TimeSpan shift) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + shift;
    }
}
