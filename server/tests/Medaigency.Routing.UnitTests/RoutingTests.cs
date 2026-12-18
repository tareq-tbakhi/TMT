using Medaigency.Routing.Application;
using Medaigency.Routing.Domain;
using Medaigency.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Medaigency.Routing.UnitTests;

public sealed class RoutingTests
{
    private static readonly IncidentReport NablusFire = new("حريق في نابلس", 32.2211, 35.2544);

    private static ResponderProfile Responder(string name, string type, double? lat, double? lon, string[] coverage, int? capacity = null) =>
        new(Guid.NewGuid(), name, type, ["FireAndRescue"], coverage, lat, lon,
            capacity is null ? [] : [new ResponderOffering("FireAndRescue", "Fire engines", capacity)], "Duty officer", "+970 2 000 0000");

    [Fact]
    public void Covering_the_area_beats_being_close_from_outside_it()
    {
        var local = Responder("Civil Defence Nablus", "FieldUnit", 32.2230, 35.2600, ["nablus"]);
        var outside = Responder("Civil Defence Tubas", "FieldUnit", 32.2300, 35.2700, ["tubas"]);

        var ranked = ResponderRanking.Rank("FireAndRescue", "nablus", NablusFire, [outside, local]);

        Assert.Equal("Civil Defence Nablus", ranked[0].Name);
        Assert.True(ranked[0].CoversArea);
        Assert.Contains(ranked[1].Reasons, r => r.Code == "outside-coverage");
    }

    [Fact]
    public void No_spare_capacity_drops_a_candidate()
    {
        var full = Responder("Full station", "FieldUnit", 32.2230, 35.2600, ["nablus"], capacity: 0);
        var spare = Responder("Spare station", "FieldUnit", 32.2400, 35.2700, ["nablus"], capacity: 3);

        Assert.Equal("Spare station", ResponderRanking.Rank("FireAndRescue", "nablus", NablusFire, [full, spare])[0].Name);
    }

    [Fact]
    public void At_most_three_candidates_and_only_with_the_capability()
    {
        ResponderProfile[] many = [.. Enumerable.Range(1, 5).Select(i => Responder($"Unit {i}", "FieldUnit", 32.2, 35.25, ["nablus"]))];
        var police = new ResponderProfile(Guid.NewGuid(), "Police", "Agency", ["RoadAndPolice"], ["nablus"], null, null, [], "", "");

        var ranked = ResponderRanking.Rank("FireAndRescue", "nablus", NablusFire, [.. many, police]);

        Assert.Equal(3, ranked.Count);
        Assert.DoesNotContain(ranked, r => r.Name == "Police");
    }

    [Fact]
    public void Nearest_governorate_and_distance()
    {
        Assert.Equal("nablus", Geography.NearestGovernorate(32.22, 35.26));
        Assert.Equal("hebron", Geography.NearestGovernorate(31.53, 35.10));
        Assert.InRange(Geography.DistanceKm(32.2211, 35.2544, 31.9038, 35.2034), 34, 37);
    }

    [Fact]
    public async Task The_router_classifies_and_ranks_per_capability()
    {
        var router = Router(new FixedClassifier(["FireAndRescue"]), [Responder("Civil Defence Nablus", "FieldUnit", 32.2230, 35.2600, ["nablus"])]);

        var result = await router.RouteAsync(NablusFire, TestContext.Current.CancellationToken);

        Assert.Equal("nablus", result.Value?.Governorate);
        Assert.Equal("Civil Defence Nablus", Assert.Single(Assert.Single(result.Value!.Routes).Candidates).Name);
    }

    [Theory]
    [InlineData("", 32.2, 35.25)]
    [InlineData("حريق", 33.9, 35.5)]
    public async Task The_router_rejects_empty_text_or_a_location_outside_the_service_area(string text, double lat, double lon)
    {
        var router = Router(new FixedClassifier(["FireAndRescue"]), []);

        Assert.Equal(Error.ValidationCode, (await router.RouteAsync(new(text, lat, lon), TestContext.Current.CancellationToken)).Error?.Code);
    }

    private static IIncidentRouter Router(IIncidentClassifier classifier, ResponderProfile[] responders) =>
        new ServiceCollection()
            .AddRoutingApplication()
            .AddSingleton(classifier)
            .AddSingleton<IResponderDirectory>(new FixedDirectory(responders))
            .BuildServiceProvider()
            .GetRequiredService<IIncidentRouter>();

    private sealed class FixedClassifier(string[] capabilities) : IIncidentClassifier
    {
        public Classification Classify(string text) => new("fire", Severity.High, capabilities, 0.9, ["حريق"], false, "test");
    }

    private sealed class FixedDirectory(ResponderProfile[] responders) : IResponderDirectory
    {
        public Task<IReadOnlyList<ResponderProfile>> GetApprovedAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<ResponderProfile>>(responders);
    }
}
