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

    public Task<OrganizationInfo?> GetAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        Calls++;
        return Task.FromResult(Items.GetValueOrDefault(organizationId));
    }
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

    public Task SetEnabledAsync(string subject, bool enabled, CancellationToken cancellationToken)
    {
        Toggled.Add((subject, enabled));
        return Task.CompletedTask;
    }
}
