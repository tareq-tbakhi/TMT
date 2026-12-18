using Medaigency.Organizations.Application;
using Medaigency.Organizations.Domain;
using Medaigency.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using static Medaigency.Organizations.UnitTests.TestData;

namespace Medaigency.Organizations.UnitTests;

public sealed class OrganizationServiceTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Get_returns_not_found_for_an_unknown_id()
    {
        var (queries, _, _) = Create();

        Assert.Equal(Error.NotFound, (await queries.GetAsync(Guid.NewGuid(), Token)).Error);
    }

    [Fact]
    public async Task List_filters_by_status()
    {
        var (queries, _, store) = Create();
        store.Items.AddRange([Registered(), Approved()]);

        var approved = await queries.ListAsync(OrganizationStatus.Approved, Token);

        Assert.Equal("Ministry of Health", Assert.Single(approved).Name);
    }

    [Fact]
    public async Task Register_saves_a_pending_organisation_with_the_registrant()
    {
        var (_, commands, store) = Create();

        var result = await commands.RegisterAsync(Command(null), Registrant, Token);

        Assert.Equal(OrganizationStatus.Pending, result.Value?.Status);
        Assert.Equal(Registrant, Assert.Single(store.Items).RegisteredBy);
        Assert.Equal(1, store.Saves);
    }

    [Fact]
    public async Task Register_under_an_unknown_parent_is_a_validation_error()
    {
        var (_, commands, store) = Create();

        var result = await commands.RegisterAsync(Command(Guid.NewGuid()), Registrant, Token);

        Assert.Equal(Error.ValidationCode, result.Error?.Code);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task Approve_saves_only_when_the_change_is_allowed()
    {
        var (_, commands, store) = Create();
        var organization = Registered();
        store.Items.Add(organization);

        Assert.False((await commands.ApproveAsync(organization.Id, Registrant, Token)).IsSuccess);
        Assert.True((await commands.ApproveAsync(organization.Id, Supervisor, Token)).IsSuccess);
        Assert.False((await commands.ApproveAsync(organization.Id, Supervisor, Token)).IsSuccess);
        Assert.Equal(1, store.Saves);
    }

    [Fact]
    public async Task Approve_checks_the_parent_as_it_is_now()
    {
        var (_, commands, store) = Create();
        var parent = Approved();
        var child = Registered("Rafidia Hospital", parent);
        parent.Suspend("Under review", Supervisor, Now);
        store.Items.AddRange([parent, child]);

        Assert.Equal(Error.ConflictCode, (await commands.ApproveAsync(child.Id, Supervisor, Token)).Error?.Code);
        Assert.True((await commands.ReinstateAsync(parent.Id, Supervisor, Token)).IsSuccess);
        Assert.True((await commands.ApproveAsync(child.Id, Supervisor, Token)).IsSuccess);
    }

    [Fact]
    public async Task Suspend_and_reject_store_the_reason()
    {
        var (_, commands, store) = Create();
        var approved = Approved();
        var pending = Registered("Field team");
        store.Items.AddRange([approved, pending]);

        Assert.True((await commands.SuspendAsync(approved.Id, new DecisionCommand("Under review"), Supervisor, Token)).IsSuccess);
        Assert.True((await commands.RejectAsync(pending.Id, new DecisionCommand("Unknown provider"), Supervisor, Token)).IsSuccess);
        Assert.Equal("Under review", approved.StatusReason);
        Assert.Equal(OrganizationStatus.Rejected, pending.Status);
    }

    [Fact]
    public async Task A_change_to_an_unknown_organisation_is_not_found()
    {
        var (_, commands, _) = Create();

        Assert.Equal(Error.NotFound, (await commands.ReinstateAsync(Guid.NewGuid(), Supervisor, Token)).Error);
    }

    private static RegisterOrganizationCommand Command(Guid? parentId) =>
        new("Civil Defence", OrganizationType.Agency, parentId, [Capability.FireAndRescue], ["hebron"],
            "Rana Saleh", "+970 59 123 4567", "focal@example.org", null);

    private static (IOrganizationService Queries, IOrganizationCommands Commands, InMemoryOrganizations Store) Create()
    {
        var store = new InMemoryOrganizations();
        var provider = new ServiceCollection()
            .AddOrganizationsApplication()
            .AddSingleton<IOrganizationRepository>(store)
            .AddSingleton<IUnitOfWork>(store)
            .BuildServiceProvider();
        return (provider.GetRequiredService<IOrganizationService>(), provider.GetRequiredService<IOrganizationCommands>(), store);
    }

    private sealed class InMemoryOrganizations : IOrganizationRepository, IUnitOfWork
    {
        public List<Organization> Items { get; } = [];

        public int Saves { get; private set; }

        public Task<Organization?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Items.FirstOrDefault(o => o.Id == id));

        public Task<Organization?> GetReadOnlyAsync(Guid id, CancellationToken cancellationToken) => GetForUpdateAsync(id, cancellationToken);

        public Task<IReadOnlyList<Organization>> ListAsync(OrganizationStatus? status, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Organization>>([.. Items.Where(o => status is null || o.Status == status)]);

        public void Add(Organization entity) => Items.Add(entity);

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(++Saves);
    }
}
