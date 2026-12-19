using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Medaigency.Organizations.Api;
using Medaigency.Organizations.Application;
using Medaigency.Organizations.Domain;
using Medaigency.Organizations.Infrastructure;
using Medaigency.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Medaigency.Api.IntegrationTests;

public sealed class OrganizationApiTests : IDisposable
{
    private readonly InMemoryOrganizations _store = new();
    private readonly ServiceHost<OrganizationEndpointsMarker> _host;

    public OrganizationApiTests() =>
        _host = new(services =>
        {
            services.AddSingleton<IOrganizationRepository>(_store);
            services.AddSingleton<IUnitOfWork>(_store);
        });

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_demo_seed_file_is_valid_and_approved()
    {
        await using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "seed", "demo-organizations.json"));

        var organizations = await DemoSeed.LoadAsync(file, Token);

        Assert.Equal(20, organizations.Count);
        Assert.All(organizations, o => Assert.Equal(OrganizationStatus.Approved, o.Status));
        Assert.All(organizations, o => Assert.NotNull(o.Latitude));
    }

    [Fact]
    public void Routing_gets_one_offering_per_capability_and_capacities_add_up_only_in_one_unit()
    {
        Offering[] offerings =
        [
            new(Capability.FireAndRescue, "Engines", 3, "fire-engine", "vehicles"),
            new(Capability.FireAndRescue, "Ladders", 1, "aerial-ladder", "vehicles"),
            new(Capability.Shelter, "Beds", 40, "shelter-beds", "beds"),
            new(Capability.Shelter, "Tents", 5, "tents", "tents"),
        ];

        var routed = OrganizationDirectoryGrpcService.PerCapability(offerings).ToList();

        Assert.Equal(2, routed.Count);
        Assert.Equal(("Engines; Ladders", 4), (routed[0].Description, routed[0].Capacity));
        Assert.False(routed[1].HasCapacity);
    }

    [Fact]
    public async Task A_body_that_does_not_bind_is_a_bad_request() =>
        Assert.Equal(HttpStatusCode.BadRequest,
            (await _host.As("system-admin").PostAsJsonAsync("/organizations", new { name = "x", type = (string?)null }, Token)).StatusCode);

    [Fact]
    public void The_migrations_match_the_model()
    {
        using var db = new OrganizationsDbContext(new DbContextOptionsBuilder<OrganizationsDbContext>().UseNpgsql("Host=unused").Options);

        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Non_managers_only_ever_see_approved_organisations()
    {
        await using (var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "seed", "demo-organizations.json")))
        {
            _store.Items.AddRange(await DemoSeed.LoadAsync(file, Token));
        }

        var pending = await _host.As("volunteer").GetFromJsonAsync<OrganizationDto[]>("/organizations?status=Pending", Json, Token);

        Assert.NotEmpty(pending!);
        Assert.All(pending!, o => Assert.Equal(OrganizationStatus.Approved, o.Status));
    }

    [Fact]
    public async Task Only_the_eoc_supervisor_decides()
    {
        var url = $"/organizations/{Guid.NewGuid()}/approve";

        Assert.Equal(HttpStatusCode.Forbidden, (await _host.As("system-admin").PostAsync(url, null, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _host.As("eoc-supervisor").PostAsync(url, null, Token)).StatusCode);
    }

    [Fact]
    public async Task Registration_with_location_and_offerings_round_trips()
    {
        var command = new
        {
            name = "Test Station",
            nameAr = "محطة تجريبية",
            briefDescription = "Fire station for the demo.",
            type = "FieldUnit",
            parentId = (Guid?)null,
            capabilities = new[] { "FireAndRescue" },
            coverage = new[] { "nablus" },
            contactName = "Duty officer",
            contactPhone = "+970 9 000 0000",
            contactEmail = "duty@example.org",
            registrationNumber = (string?)null,
            latitude = 32.22,
            longitude = 35.26,
            offerings = new[] { new { capability = "FireAndRescue", description = "Fire engine", capacity = 2 } },
        };

        var response = await _host.As("system-admin").PostAsJsonAsync("/organizations", command, Token);
        var created = await response.Content.ReadFromJsonAsync<OrganizationDto>(Json, Token);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(32.22, created!.Latitude);
        Assert.Equal(2, Assert.Single(created.Offerings).Capacity);
        Assert.Contains("محطة تجريبية", await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Staff_see_a_profile_without_contacts_vetting_or_permissions_and_only_once_approved()
    {
        var command = new
        {
            name = "Ward Clinic",
            nameAr = "عيادة الورد",
            briefDescription = "Primary care clinic.",
            type = "Facility",
            capabilities = new[] { "PrimaryCare" },
            coverage = new[] { "hebron" },
            contactName = "Duty nurse",
            contactPhone = "+970 2 000 0000",
            contactEmail = "duty@example.org",
            registrationNumber = "PS-1",
            adminContact = new { name = "Admin", phone = "+970 59 000 0000", email = "admin@example.org" },
        };
        var created = await (await _host.As("system-admin").PostAsJsonAsync("/organizations", command, Token)).Content.ReadFromJsonAsync<OrganizationDto>(Json, Token);
        var url = $"/organizations/{created!.Id}";

        Assert.Equal(HttpStatusCode.NotFound, (await _host.As("volunteer").GetAsync(url, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _host.As("eoc-supervisor").PostAsync(url + "/approve", null, Token)).StatusCode);

        var shown = await _host.As("volunteer").GetFromJsonAsync<OrganizationDto>(url, Json, Token);
        var full = await _host.As("system-admin").GetFromJsonAsync<OrganizationDto>(url, Json, Token);
        Assert.Null(shown!.Permissions);
        Assert.Null(shown.AdminContact);
        Assert.Null(shown.RegistrationNumber);
        Assert.NotNull(full!.Permissions);
        Assert.Equal("admin@example.org", full.AdminContact?.Email);
    }

    [Theory]
    [InlineData("volunteer", "PUT", "/organizations/{0}")]
    [InlineData("org-admin", "PUT", "/organizations/{0}")]
    [InlineData("eoc-supervisor", "POST", "/lookups")]
    [InlineData("org-admin", "PUT", "/lookups/{0}")]
    [InlineData("citizen", "GET", "/lookups")]
    [InlineData("crisis-coordinator", "GET", "/organizations/mine")]
    [InlineData("system-admin", "PUT", "/organizations/{0}/profile")]
    [InlineData("org-admin", "POST", "/organizations/{0}/changes/approve")]
    public async Task Only_the_platform_side_edits_profiles_and_only_the_system_admin_keeps_lookups(string roles, string method, string path)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), string.Format(System.Globalization.CultureInfo.InvariantCulture, path, Guid.NewGuid()))
        {
            Content = method == "GET" ? null : JsonContent.Create(new { }),
        };

        Assert.Equal(HttpStatusCode.Forbidden, (await _host.As(roles).SendAsync(request, Token)).StatusCode);
    }

    [Fact]
    public async Task An_org_admin_without_an_organisation_in_the_token_sees_nothing_and_changes_nothing()
    {
        var mine = await _host.As("org-admin").GetFromJsonAsync<OrganizationDto[]>("/organizations/mine", Json, Token);
        var edit = await _host.As("org-admin").PutAsJsonAsync($"/organizations/{Guid.NewGuid()}/profile", new { name = "x" }, Token);

        Assert.Empty(mine!);
        Assert.Equal(HttpStatusCode.NotFound, edit.StatusCode);
    }

    public void Dispose() => _host.Dispose();

    private sealed class InMemoryOrganizations : IOrganizationRepository, IUnitOfWork
    {
        public List<Organization> Items { get; } = [];

        public Task<Organization?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Items.FirstOrDefault(o => o.Id == id));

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

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(1);
    }
}
