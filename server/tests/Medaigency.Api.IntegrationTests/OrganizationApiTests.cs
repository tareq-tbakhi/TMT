using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Medaigency.Organizations.Api;
using Medaigency.Organizations.Application;
using Medaigency.Organizations.Domain;
using Medaigency.Organizations.Infrastructure;
using Medaigency.SharedKernel;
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
    }

    [Theory]
    [InlineData("volunteer", "PUT", "/organizations/{0}")]
    [InlineData("org-admin", "PUT", "/organizations/{0}")]
    [InlineData("eoc-supervisor", "POST", "/lookups")]
    [InlineData("org-admin", "PUT", "/lookups/{0}")]
    [InlineData("citizen", "GET", "/lookups")]
    public async Task Only_the_platform_side_edits_profiles_and_only_the_system_admin_keeps_lookups(string roles, string method, string path)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), string.Format(System.Globalization.CultureInfo.InvariantCulture, path, Guid.NewGuid()))
        {
            Content = method == "GET" ? null : JsonContent.Create(new { }),
        };

        Assert.Equal(HttpStatusCode.Forbidden, (await _host.As(roles).SendAsync(request, Token)).StatusCode);
    }

    public void Dispose() => _host.Dispose();

    private sealed class InMemoryOrganizations : IOrganizationRepository, IUnitOfWork
    {
        public List<Organization> Items { get; } = [];

        public Task<Organization?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Items.FirstOrDefault(o => o.Id == id));

        public Task<Organization?> GetReadOnlyAsync(Guid id, CancellationToken cancellationToken) => GetForUpdateAsync(id, cancellationToken);

        public Task<IReadOnlyList<Organization>> ListAsync(OrganizationStatus? status, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Organization>>([.. Items.Where(o => status is null || o.Status == status)]);

        public void Add(Organization entity) => Items.Add(entity);

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(1);
    }
}
