using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Medaigency.Incidents.Api;
using Medaigency.Incidents.Application;
using Medaigency.Incidents.Domain;
using Medaigency.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Medaigency.Api.IntegrationTests;

public sealed class IncidentApiTests : IDisposable
{
    private readonly InMemoryIncidents _store = new();
    private readonly ServiceHost<IncidentEndpointsMarker> _host;

    public IncidentApiTests() =>
        _host = new(services =>
        {
            services.AddSingleton<IIncidentRepository>(_store);
            services.AddSingleton<IUnitOfWork>(_store);
            services.AddSingleton<IIncidentRouter, FixedRouter>();
        });

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Health_is_open_and_incidents_need_a_staff_role()
    {
        Assert.Equal(HttpStatusCode.OK, (await _host.As(null).GetAsync("/health", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _host.As(null).GetAsync("/incidents", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _host.As("citizen").GetAsync("/incidents", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _host.As("volunteer").GetAsync("/incidents", Token)).StatusCode);
    }

    [Fact]
    public async Task Reporters_report_and_get_the_routing_back_as_json()
    {
        var report = new { title = "Fire", description = "حريق في عمارة سكنية", latitude = 32.22, longitude = 35.25 };

        Assert.Equal(HttpStatusCode.Forbidden, (await _host.As("volunteer").PostAsJsonAsync("/incidents", report, Token)).StatusCode);
        var response = await _host.As("civil-defence-officer").PostAsJsonAsync("/incidents", report, Token);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token));
        var incident = body.RootElement.GetProperty("incident");
        Assert.Equal("High", incident.GetProperty("severity").GetString());
        Assert.Equal("Proposed", incident.GetProperty("assignments")[0].GetProperty("status").GetString());
        Assert.Equal("nablus", JsonDocument.Parse(body.RootElement.GetProperty("routingJson").GetString()!).RootElement.GetProperty("governorate").GetString());
    }

    [Fact]
    public async Task Only_coordinators_request_organisations_and_close()
    {
        var incident = Incident.Report("Fire", "حريق", 32.22, 35.25, FixedRouter.Decision, "reporter", DateTimeOffset.UtcNow).Value!;
        _store.Items.Add(incident);
        var request = $"/incidents/{incident.Id}/assignments/{incident.Assignments[0].Id}/request";

        Assert.Equal(HttpStatusCode.Forbidden, (await _host.As("civil-defence-officer").PostAsync(request, null, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _host.As("crisis-coordinator").PostAsync(request, null, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _host.As("crisis-coordinator").PostAsync(request, null, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _host.As("eoc-supervisor").PostAsync($"/incidents/{incident.Id}/close", null, Token)).StatusCode);
        Assert.Equal(IncidentStatus.Closed, incident.Status);
    }

    [Fact]
    public async Task Invalid_reports_are_rejected_with_400()
    {
        var response = await _host.As("crisis-coordinator").PostAsJsonAsync("/incidents", new { title = "", description = "x", latitude = 32.2, longitude = 35.2 }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    public void Dispose() => _host.Dispose();

    private sealed class FixedRouter : IIncidentRouter
    {
        public static readonly RoutingDecision Decision = new(
            "fire", Severity.High, 0.8, false, "simulation-v1", "nablus",
            [new(Guid.NewGuid(), "Civil Defence Nablus", "FireAndRescue", 95, 1)], """{"governorate":"nablus"}""");

        public Task<Result<RoutingDecision>> RouteAsync(string text, double latitude, double longitude, CancellationToken cancellationToken) =>
            Task.FromResult(Result<RoutingDecision>.Success(Decision));
    }

    private sealed class InMemoryIncidents : IIncidentRepository, IUnitOfWork
    {
        public List<Incident> Items { get; } = [];

        public Task<Incident?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Items.FirstOrDefault(i => i.Id == id));

        public Task<Incident?> GetReadOnlyAsync(Guid id, CancellationToken cancellationToken) => GetForUpdateAsync(id, cancellationToken);

        public Task<IReadOnlyList<IncidentDto>> ListAsync(IncidentStatus? status, Guid? organizationId, int limit, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<IncidentDto>>([.. Items.Select(i => i.ToDto())]);

        public void Add(Incident entity) => Items.Add(entity);

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(1);
    }
}
