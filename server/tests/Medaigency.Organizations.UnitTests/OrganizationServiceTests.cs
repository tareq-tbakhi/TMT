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

    [Fact]
    public async Task Register_accepts_only_active_lookups_that_fit_the_capability()
    {
        var (_, commands, _) = Create();
        var wrongCategory = Command(null) with { Offerings = [new(Capability.FireAndRescue, "Ambulances", 3, "als-ambulance")] };
        var unknownUnit = Command(null) with { Offerings = [new(Capability.FireAndRescue, "Engines", 3, "fire-engine", "litres")] };
        var good = Command(null) with
        {
            Offerings = [new(Capability.FireAndRescue, "Engines", 3, "fire-engine", "vehicles"), new(Capability.FireAndRescue, "Rescue", 1, "search-and-rescue", "teams")],
            FieldWork = new FieldWork(true, ["rescue-team"], 40, 5),
        };

        Assert.Equal(Error.ValidationCode, (await commands.RegisterAsync(wrongCategory, Registrant, Token)).Error?.Code);
        Assert.Equal(Error.ValidationCode, (await commands.RegisterAsync(unknownUnit, Registrant, Token)).Error?.Code);
        var registered = await commands.RegisterAsync(good, Registrant, Token);
        Assert.Equal(2, registered.Value?.Offerings.Count);
        Assert.Equal(["rescue-team"], registered.Value?.FieldWork.TeamTypes);
    }

    [Fact]
    public async Task An_edit_keeps_a_retired_code_the_organisation_already_has_but_cannot_add_one()
    {
        var lookups = new InMemoryLookups();
        var (_, commands, _) = Create(lookups);
        var registered = await commands.RegisterAsync(Command(null) with { Offerings = [new(Capability.FireAndRescue, "Engines", 3, "fire-engine", "vehicles")] }, Registrant, Token);
        lookups.Retire("fire-engine");
        lookups.Retire("search-and-rescue");

        var kept = await commands.UpdateAsync(registered.Value!.Id, Command(null) with { Offerings = [new(Capability.FireAndRescue, "Four engines", 4, "fire-engine", "vehicles")] }, Supervisor, Token);
        var added = await commands.UpdateAsync(registered.Value.Id, Command(null) with { Offerings = [new(Capability.FireAndRescue, "Rescue", 1, "search-and-rescue")] }, Supervisor, Token);

        Assert.True(kept.IsSuccess);
        Assert.Equal(Error.ValidationCode, added.Error?.Code);
    }

    [Fact]
    public async Task Update_keeps_type_and_parent_and_saves_permissions()
    {
        var (_, commands, store) = Create();
        var organization = Registered();
        store.Items.Add(organization);
        var edit = Command(Guid.NewGuid()) with
        {
            Type = OrganizationType.Ngo,
            BriefDescription = "Fire, rescue and hazmat for Hebron.",
            Permissions = new OrganizationPermissions(["incidents"], ["hebron"], DataSensitivity.Confidential, 5),
        };

        var result = await commands.UpdateAsync(organization.Id, edit, Supervisor, Token);

        Assert.Equal(OrganizationType.Agency, result.Value?.Type);
        Assert.Null(result.Value?.ParentId);
        Assert.Equal("Fire, rescue and hazmat for Hebron.", result.Value?.BriefDescription);
        Assert.Equal(5, result.Value?.Permissions?.MaxUsers);
        Assert.Equal(Supervisor, organization.ChangedBy);
    }

    [Fact]
    public async Task Update_with_bad_permissions_saves_nothing()
    {
        var (_, commands, store) = Create();
        var organization = Registered();
        store.Items.Add(organization);

        var result = await commands.UpdateAsync(organization.Id, Command(null) with { Permissions = new(["everything"], [], DataSensitivity.Public, 5) }, Supervisor, Token);

        Assert.Equal(Error.ValidationCode, result.Error?.Code);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task Lookups_need_both_names_and_a_unique_code_and_are_retired_not_deleted()
    {
        var lookups = new InMemoryLookups();
        var service = new ServiceCollection().AddOrganizationsApplication()
            .AddSingleton<ILookupRepository>(lookups).AddSingleton<IUnitOfWork>(lookups)
            .AddSingleton<IOrganizationRepository>(new InMemoryOrganizations())
            .BuildServiceProvider().GetRequiredService<ILookupService>();

        Assert.Equal(Error.ConflictCode, (await service.CreateAsync(new(LookupKind.Skill, "paramedic", "Paramedic", "مسعف", null), Token)).Error?.Code);
        Assert.Equal(Error.ValidationCode, (await service.CreateAsync(new(LookupKind.Skill, "Bad Code", "X", "س", null), Token)).Error?.Code);
        Assert.Equal(Error.ValidationCode, (await service.CreateAsync(new(LookupKind.ServiceKind, "drone", "Drone", "طائرة", null), Token)).Error?.Code);
        var created = await service.CreateAsync(new(LookupKind.Skill, "translator", "Translator", "ترجمة", null), Token);
        var retired = await service.UpdateAsync(created.Value!.Id, new("Translator", "ترجمة", IsActive: false), Token);

        Assert.False(retired.Value?.IsActive);
        Assert.DoesNotContain(await service.ListAsync(includeInactive: false, Token), l => l.Code == "translator");
    }

    [Fact]
    public async Task An_org_admin_edits_only_inside_its_own_approved_organisation()
    {
        var (queries, commands, store) = Create();
        var ministry = Approved();
        var hospital = Registered("Rafidia Hospital", ministry);
        hospital.Approve(ministry, Supervisor, Now);
        var other = Approved("Civil Defence");
        store.Items.AddRange([ministry, hospital, other]);
        var edit = Command(null) with { ContactName = "Night duty officer" };

        Assert.True((await commands.UpdateOwnAsync(hospital.Id, edit, "org-admin", ministry.Id, Token)).IsSuccess);
        Assert.Equal(Error.NotFound, (await commands.UpdateOwnAsync(other.Id, edit, "org-admin", ministry.Id, Token)).Error);
        Assert.Equal(Error.NotFound, (await commands.UpdateOwnAsync(ministry.Id, edit, "org-admin", hospital.Id, Token)).Error);
        Assert.Equal(2, (await queries.ListWithinAsync(ministry.Id, Token)).Count);

        ministry.Suspend("Under review", Supervisor, Now);
        Assert.Equal(Error.NotFound, (await commands.UpdateOwnAsync(hospital.Id, edit, "org-admin", ministry.Id, Token)).Error);
    }

    private static RegisterOrganizationCommand Command(Guid? parentId) =>
        new("Civil Defence", OrganizationType.Agency, parentId, [Capability.FireAndRescue], ["hebron"],
            "Rana Saleh", "+970 59 123 4567", "focal@example.org", null, BriefDescription: "Fire and rescue for Hebron.", NameAr: "الدفاع المدني");

    private static (IOrganizationService Queries, IOrganizationCommands Commands, InMemoryOrganizations Store) Create(InMemoryLookups? lookups = null)
    {
        var store = new InMemoryOrganizations();
        var provider = new ServiceCollection()
            .AddOrganizationsApplication()
            .AddSingleton<IOrganizationRepository>(store)
            .AddSingleton<IUnitOfWork>(store)
            .AddSingleton<ILookupRepository>(lookups ?? new InMemoryLookups())
            .BuildServiceProvider();
        return (provider.GetRequiredService<IOrganizationService>(), provider.GetRequiredService<IOrganizationCommands>(), store);
    }

    private sealed class InMemoryLookups : ILookupRepository, IUnitOfWork
    {
        private readonly List<Lookup> _items =
        [
            Lookup.Create(LookupKind.ServiceKind, "fire-engine", "Fire engine", "سيارة إطفاء", Capability.FireAndRescue).Value!,
            Lookup.Create(LookupKind.ServiceKind, "search-and-rescue", "Search and rescue", "بحث وإنقاذ", Capability.FireAndRescue).Value!,
            Lookup.Create(LookupKind.ServiceKind, "als-ambulance", "ALS ambulance", "إسعاف متقدم", Capability.AmbulanceTransport).Value!,
            Lookup.Create(LookupKind.CapacityUnit, "vehicles", "Vehicles", "مركبات", null).Value!,
            Lookup.Create(LookupKind.CapacityUnit, "teams", "Teams", "فرق", null).Value!,
            Lookup.Create(LookupKind.TeamType, "rescue-team", "Rescue team", "فريق إنقاذ", null).Value!,
            Lookup.Create(LookupKind.Skill, "paramedic", "Paramedic", "مسعف", null).Value!,
        ];

        public Task<Lookup?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(_items.FirstOrDefault(l => l.Id == id));

        public Task<IReadOnlyList<Lookup>> ListAsync(bool includeInactive, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Lookup>>([.. _items.Where(l => includeInactive || l.IsActive)]);

        public Task<bool> ExistsAsync(LookupKind kind, string code, CancellationToken cancellationToken) =>
            Task.FromResult(_items.Any(l => l.Kind == kind && l.Code == code));

        public void Add(Lookup entity) => _items.Add(entity);

        public void Retire(string code) => _items.First(l => l.Code == code).SetActive(false);

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(1);
    }

    private sealed class InMemoryOrganizations : IOrganizationRepository, IUnitOfWork
    {
        public List<Organization> Items { get; } = [];

        public int Saves { get; private set; }

        public Task<Organization?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Items.FirstOrDefault(o => o.Id == id));

        public Task<OrganizationLink?> GetLinkAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Items.FirstOrDefault(o => o.Id == id) is { } o ? new OrganizationLink(o.ParentId, o.Status) : null);

        public Task<Organization?> GetReadOnlyAsync(Guid id, CancellationToken cancellationToken) => GetForUpdateAsync(id, cancellationToken);

        public Task<IReadOnlyList<Organization>> ListAsync(OrganizationStatus? status, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Organization>>([.. Items.Where(o => status is null || o.Status == status)]);

        public Task<IReadOnlyList<OrganizationSummaryDto>> ListSummariesAsync(OrganizationStatus? status, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<OrganizationSummaryDto>>([.. Items.Where(o => status is null || o.Status == status).Select(o => new OrganizationSummaryDto(
                o.Id, o.Name, o.NameAr, o.Type, o.ParentId, o.Status, o.BriefDescription, o.BriefDescriptionAr, o.Capabilities, o.Coverage,
                o.Latitude, o.Longitude, o.Offerings, o.ContactName, o.ContactPhone, o.ContactEmail, o.PendingChange != null))]);

        public Task<IReadOnlyList<Organization>> ListForReviewAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Organization>>([.. Items.Where(o => o.Status == OrganizationStatus.Pending || o.PendingChange is not null)]);

        public void Add(Organization entity) => Items.Add(entity);

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(++Saves);
    }
}
