using Medaigency.Identity.Application;
using Medaigency.Identity.Domain;
using Medaigency.SharedKernel;

namespace Medaigency.Identity.UnitTests;

internal sealed class FakeUser(string subject, params string[] roles) : ICurrentUser
{
    public string Subject => subject;

    public IReadOnlyCollection<string> Roles => roles;
}

internal sealed class FakeProfiles : IUserProfileRepository, IUnitOfWork
{
    public List<UserProfile> Items { get; } = [];

    public int Saves { get; private set; }

    public bool FailSave { get; set; }

    public Task<UserProfile?> GetBySubjectAsync(string subject, CancellationToken cancellationToken) =>
        Task.FromResult(Items.FirstOrDefault(p => p.Subject == subject));

    public Task<UserProfile?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Items.FirstOrDefault(p => p.Id == id));

    public Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken) =>
        Task.FromResult(Items.Any(p => p.Email == email));

    public Task<IReadOnlyList<UserProfile>> ListByOrganizationAsync(Guid organizationId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<UserProfile>>([.. Items.Where(p => p.OrganizationId == organizationId)]);

    public Task<int> CountByOrganizationAsync(Guid organizationId, CancellationToken cancellationToken) =>
        Task.FromResult(Items.Count(p => p.OrganizationId == organizationId));

    public Task<IReadOnlyList<UserProfile>> ListExpiredAsync(DateOnly today, Guid afterId, int limit, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<UserProfile>>([.. Items.Where(p => p.AccessUntil < today && !p.IsDisabled && p.Id.CompareTo(afterId) > 0).OrderBy(p => p.Id).Take(limit)]);

    public Task<int> CountActiveInTeamAsync(Guid teamId, CancellationToken cancellationToken) => Task.FromResult(Items.Count(p => p.TeamId == teamId && !p.IsDisabled));

    public Task<IReadOnlyList<UserProfile>> ListInTeamAsync(Guid teamId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<UserProfile>>([.. Items.Where(p => p.TeamId == teamId)]);

    public void Add(UserProfile entity) => Items.Add(entity);

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken)
    {
        Saves++;
        return FailSave ? throw new InvalidOperationException("Database down.") : Task.FromResult(1);
    }
}

internal sealed class FakeDirectory : IOrganizationDirectory
{
    public Dictionary<Guid, OrganizationInfo> Items { get; } = [];

    public int Calls { get; private set; }

    /// <summary>Active skill codes; null plays a directory that cannot answer.</summary>
    public IReadOnlyList<string>? Skills { get; set; } = ["paramedic", "driver"];

    public Task<OrganizationInfo?> GetAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        Calls++;
        return Task.FromResult(Items.GetValueOrDefault(organizationId));
    }

    public Task<IReadOnlyList<string>?> ActiveLookupCodesAsync(string kind, CancellationToken cancellationToken) =>
        Task.FromResult(kind == "Skill" ? Skills : []);
}

internal sealed class FakeTeams : IFieldTeamRepository
{
    public List<FieldTeam> Items { get; } = [];

    public Task<FieldTeam?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Items.FirstOrDefault(t => t.Id == id));

    public Task<IReadOnlyList<(FieldTeam Team, int Members)>> ListByOrganizationAsync(Guid organizationId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<(FieldTeam, int)>>([.. Items.Where(t => t.OrganizationId == organizationId).Select(t => (t, 0))]);

    public Task<IReadOnlyList<FieldTeam>> ListLedByAsync(Guid memberId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<FieldTeam>>([.. Items.Where(t => t.LeaderId == memberId)]);

    public void Add(FieldTeam entity) => Items.Add(entity);

    public void Remove(FieldTeam team) => Items.Remove(team);
}

internal sealed class FakeIdentityProvider : IIdentityProvider
{
    public List<NewAccount> Created { get; } = [];

    public List<string> Deleted { get; } = [];

    public List<(string Subject, bool Enabled)> Toggled { get; } = [];

    public Task<Result<string>> CreateAccountAsync(NewAccount account, CancellationToken cancellationToken)
    {
        Created.Add(account);
        return Task.FromResult(Result<string>.Success($"kc-{Created.Count}"));
    }

    public Task DeleteAccountAsync(string subject, CancellationToken cancellationToken)
    {
        Deleted.Add(subject);
        return Task.CompletedTask;
    }

    public List<(string Subject, string From, string To)> RoleChanges { get; } = [];

    public List<string> Resets { get; } = [];

    /// <summary>Roles given in Keycloak alone, by subject; others hold just the role our record shows.</summary>
    public Dictionary<string, AccountRoles> KeycloakRoles { get; } = [];

    /// <summary>Subjects whose disabling fails, as a Keycloak outage for one account would.</summary>
    public HashSet<string> FailFor { get; } = [];

    /// <summary>The first role change throws, as Keycloak going down part-way would.</summary>
    public bool FailRoleChange { get; set; }

    public Func<string, string>? RoleOf { get; set; }

    public Task<AccountRoles?> GetRolesAsync(string subject, CancellationToken cancellationToken) =>
        Task.FromResult<AccountRoles?>(KeycloakRoles.GetValueOrDefault(subject) ?? new AccountRoles(RoleOf is null ? [] : [RoleOf(subject)], false));

    public Task SetEnabledAsync(string subject, bool enabled, CancellationToken cancellationToken)
    {
        if (FailFor.Contains(subject))
        {
            throw new HttpRequestException("Keycloak down for this account.");
        }

        Toggled.Add((subject, enabled));
        return Task.CompletedTask;
    }

    public Task ChangeRoleAsync(string subject, string oldRole, string newRole, CancellationToken cancellationToken)
    {
        RoleChanges.Add((subject, oldRole, newRole));
        if (FailRoleChange)
        {
            FailRoleChange = false;
            throw new HttpRequestException("Keycloak failed after removing the old role.");
        }

        return Task.CompletedTask;
    }

    public Task ResetSignInAsync(string subject, string temporaryPassword, CancellationToken cancellationToken)
    {
        Resets.Add(subject);
        return Task.CompletedTask;
    }
}
