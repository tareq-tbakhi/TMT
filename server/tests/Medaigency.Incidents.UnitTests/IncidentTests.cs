using Medaigency.Incidents.Application;
using Medaigency.Incidents.Domain;
using Medaigency.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Medaigency.Incidents.UnitTests;

public sealed class IncidentTests
{
    private const string Reporter = "reporter-sub";
    private const string Coordinator = "coordinator-sub";
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 9, 0, 0, TimeSpan.Zero);
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static readonly RoutingDecision Routed = new(
        "fire", Severity.High, 0.8, false, "simulation-v1", "nablus",
        [new(Guid.NewGuid(), "Civil Defence Nablus", "FireAndRescue", 95, 1), new(Guid.NewGuid(), "Nablus Fire", "FireAndRescue", 80, 2)],
        """{"governorate":"nablus"}""");

    private static Incident Reported() => Incident.Report("Fire", "حريق في عمارة", 32.22, 35.25, Routed, Reporter, Now).Value!;

    [Fact]
    public void A_report_keeps_the_routing_and_its_proposals()
    {
        var incident = Reported();

        Assert.Equal(IncidentStatus.Open, incident.Status);
        Assert.Equal("nablus", incident.Governorate);
        Assert.Equal(2, incident.Assignments.Count);
        Assert.All(incident.Assignments, a => Assert.Equal(AssignmentStatus.Proposed, a.Status));
    }

    [Theory]
    [InlineData("", "text", 32.2, 35.2)]
    [InlineData("Fire", "", 32.2, 35.2)]
    [InlineData("Fire", "text", 40.0, 35.2)]
    public void A_report_needs_a_title_a_description_and_a_location_in_the_service_area(string title, string description, double lat, double lon) =>
        Assert.Equal(Error.ValidationCode, Incident.Report(title, description, lat, lon, Routed, Reporter, Now).Error?.Code);

    [Fact]
    public void Requesting_a_proposal_makes_the_incident_active_once()
    {
        var incident = Reported();
        var proposal = incident.Assignments[0].Id;

        Assert.True(incident.RequestAssignment(proposal, Coordinator, Now).IsSuccess);
        Assert.Equal(IncidentStatus.Active, incident.Status);
        Assert.Equal(Error.ConflictCode, incident.RequestAssignment(proposal, Coordinator, Now).Error?.Code);
        Assert.Equal(Error.NotFound, incident.RequestAssignment(Guid.NewGuid(), Coordinator, Now).Error);
    }

    [Fact]
    public void Close_and_cancel_end_the_incident()
    {
        var closed = Reported();
        Assert.True(closed.Close(Coordinator, Now).IsSuccess);
        Assert.Equal(Error.ConflictCode, closed.RequestAssignment(closed.Assignments[0].Id, Coordinator, Now).Error?.Code);

        var cancelled = Reported();
        Assert.Equal(Error.ValidationCode, cancelled.Cancel(" ", Coordinator, Now).Error?.Code);
        Assert.True(cancelled.Cancel("Duplicate report", Coordinator, Now).IsSuccess);
        Assert.Equal(Error.ConflictCode, cancelled.Close(Coordinator, Now).Error?.Code);
    }

    [Fact]
    public async Task Reporting_routes_then_saves_and_returns_the_json()
    {
        var (commands, store) = Create(Result<RoutingDecision>.Success(Routed));

        var result = await commands.ReportAsync(new("Fire", "حريق في عمارة", 32.22, 35.25), Reporter, Token);

        Assert.Equal("""{"governorate":"nablus"}""", result.Value?.RoutingJson);
        Assert.Equal(2, result.Value?.Incident.Assignments.Count);
        Assert.Equal(1, store.Saves);
    }

    [Fact]
    public async Task When_the_router_is_down_the_incident_is_recorded_for_review()
    {
        var (commands, store) = Create(Result<RoutingDecision>.Success(RoutingDecision.Unavailable("unknown")));

        var result = await commands.ReportAsync(new("Fire", "حريق", 32.22, 35.25), Reporter, Token);

        Assert.True(result.Value?.Incident.NeedsReview);
        Assert.Empty(result.Value!.Incident.Assignments);
        Assert.Single(store.Items);
    }

    [Fact]
    public async Task A_rejected_report_is_not_saved()
    {
        var (commands, store) = Create(Result<RoutingDecision>.Failure(Error.Validation("outside")));

        Assert.Equal(Error.ValidationCode, (await commands.ReportAsync(new("Fire", "حريق", 32.22, 35.25), Reporter, Token)).Error?.Code);
        Assert.Equal(0, store.Saves);
    }

    private static (IIncidentCommands Commands, InMemoryIncidents Store) Create(Result<RoutingDecision> routing)
    {
        var store = new InMemoryIncidents();
        var provider = new ServiceCollection()
            .AddIncidentsApplication()
            .AddSingleton<IIncidentRepository>(store)
            .AddSingleton<IUnitOfWork>(store)
            .AddSingleton<IIncidentRouter>(new FixedRouter(routing))
            .BuildServiceProvider();
        return (provider.GetRequiredService<IIncidentCommands>(), store);
    }

    private sealed class FixedRouter(Result<RoutingDecision> result) : IIncidentRouter
    {
        public Task<Result<RoutingDecision>> RouteAsync(string text, double latitude, double longitude, CancellationToken cancellationToken) => Task.FromResult(result);
    }

    private sealed class InMemoryIncidents : IIncidentRepository, IUnitOfWork
    {
        public List<Incident> Items { get; } = [];

        public int Saves { get; private set; }

        public Task<Incident?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Items.FirstOrDefault(i => i.Id == id));

        public Task<Incident?> GetReadOnlyAsync(Guid id, CancellationToken cancellationToken) => GetForUpdateAsync(id, cancellationToken);

        public Task<IReadOnlyList<IncidentDto>> ListAsync(IncidentStatus? status, Guid? organizationId, int limit, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<IncidentDto>>([.. Items.Where(i => status is null || i.Status == status).Take(limit).Select(i => i.ToDto())]);

        public void Add(Incident entity) => Items.Add(entity);

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(++Saves);
    }
}
