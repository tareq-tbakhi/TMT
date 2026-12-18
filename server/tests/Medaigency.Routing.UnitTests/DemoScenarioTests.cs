using System.Text.Json;
using Medaigency.Routing.Domain;
using Medaigency.Routing.Infrastructure;

namespace Medaigency.Routing.UnitTests;

/// <summary>The demo script (deploy/DEMO.md) run through the real rules and the real seed organisations.</summary>
public sealed class DemoScenarioTests
{
    private static readonly RuleBasedClassifier Classifier = new(Path.Combine(AppContext.BaseDirectory, "classification-rules.json"));
    private static readonly ResponderProfile[] Seed = LoadSeed();

    [Fact]
    public void A_fire_in_nablus_goes_to_nablus_fire_services_and_ambulances()
    {
        var report = new IncidentReport("حريق في عمارة سكنية. حريق في الطابق الثالث ودخان كثيف، يوجد أطفال عالقين ومصابين", 32.2215, 35.2590);
        var governorate = Geography.NearestGovernorate(report.Latitude, report.Longitude);

        var fire = ResponderRanking.Rank("FireAndRescue", governorate, report, Seed);
        var ambulance = ResponderRanking.Rank("AmbulanceTransport", governorate, report, Seed);
        var beds = ResponderRanking.Rank("HospitalBeds", governorate, report, Seed);

        Assert.Equal("nablus", governorate);
        Assert.Contains(fire[0].Name, new[] { "Civil Defence Nablus", "Nablus Municipality Fire Department" });
        Assert.All(fire, r => Assert.True(r.CoversArea));
        Assert.Equal("PRCS EMS Nablus", ambulance[0].Name);
        Assert.Equal("Rafidia Surgical Hospital", beds[0].Name);
        Assert.Equal(Severity.Critical, Classifier.Classify(report.Text).Severity);
    }

    [Fact]
    public void A_crash_near_ramallah_goes_to_ramallah_ambulances_and_hospital()
    {
        var report = new IncidentReport("Car accident. Car accident with a bus, 6 injured", 31.93, 35.21);
        var governorate = Geography.NearestGovernorate(report.Latitude, report.Longitude);

        Assert.Equal("ramallah-al-bireh", governorate);
        Assert.Equal("PRCS EMS Ramallah", ResponderRanking.Rank("AmbulanceTransport", governorate, report, Seed)[0].Name);
        Assert.Equal("Palestine Medical Complex", ResponderRanking.Rank("HospitalBeds", governorate, report, Seed)[0].Name);
        Assert.Equal("Palestinian Police", ResponderRanking.Rank("RoadAndPolice", governorate, report, Seed)[0].Name);
    }

    private static ResponderProfile[] LoadSeed()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "seed", "demo-organizations.json")));
        return
        [
            .. document.RootElement.GetProperty("organizations").EnumerateArray().Select(o => new ResponderProfile(
                Guid.NewGuid(),
                o.GetProperty("name").GetString()!,
                o.GetProperty("type").GetString()!,
                [.. o.GetProperty("capabilities").EnumerateArray().Select(c => c.GetString()!)],
                [.. o.GetProperty("coverage").EnumerateArray().Select(c => c.GetString()!)],
                o.GetProperty("latitude").GetDouble(),
                o.GetProperty("longitude").GetDouble(),
                [.. o.GetProperty("offerings").EnumerateArray().Select(f => new ResponderOffering(
                    f.GetProperty("capability").GetString()!,
                    f.GetProperty("description").GetString()!,
                    f.GetProperty("capacity").ValueKind == JsonValueKind.Number ? f.GetProperty("capacity").GetInt32() : null))],
                o.GetProperty("contactName").GetString()!,
                o.GetProperty("contactPhone").GetString()!)),
        ];
    }
}
