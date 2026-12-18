using Medaigency.SharedKernel;
using Medaigency.SosIntake.Application;
using Medaigency.SosIntake.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace Medaigency.SosIntake.UnitTests;

public sealed class SosIntakeServiceTests
{
    public static TheoryData<double?, double?> BadLocations => new()
    {
        { null, 35.2 },
        { 31.9, null },
        { 91, 35.2 },
        { 31.9, -181 },
        { double.NaN, 35.2 },
    };

    [Theory]
    [MemberData(nameof(BadLocations))]
    public async Task A_missing_or_invalid_location_is_rejected(double? latitude, double? longitude)
    {
        var (service, store) = Create();

        var result = await service.SubmitAsync("user-1", new SubmitSosCommand(latitude, longitude, "Fire near the school"), TestContext.Current.CancellationToken);

        Assert.Equal(Error.ValidationCode, result.Error?.Code);
        Assert.Empty(store.Items);
    }

    [Fact]
    public async Task A_description_over_the_limit_is_rejected()
    {
        var (service, _) = Create();

        var result = await service.SubmitAsync(
            "user-1", new SubmitSosCommand(31.9, 35.2, new string('x', SosReport.MaxDescriptionLength + 1)), TestContext.Current.CancellationToken);

        Assert.Equal(Error.ValidationCode, result.Error?.Code);
    }

    [Fact]
    public async Task A_valid_report_is_saved_once()
    {
        var (service, store) = Create();

        var result = await service.SubmitAsync("user-1", new SubmitSosCommand(31.9, 35.2, "  Fire near the school  "), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal("Fire near the school", Assert.Single(store.Items).Description);
        Assert.Equal(1, store.Saves);
    }

    private static (ISosIntakeService Service, FakeReports Store) Create()
    {
        var store = new FakeReports();
        var service = new ServiceCollection()
            .AddSosIntakeApplication()
            .AddSingleton<ISosReportRepository>(store)
            .AddSingleton<IUnitOfWork>(store)
            .BuildServiceProvider()
            .GetRequiredService<ISosIntakeService>();
        return (service, store);
    }

    private sealed class FakeReports : ISosReportRepository, IUnitOfWork
    {
        public List<SosReport> Items { get; } = [];

        public int Saves { get; private set; }

        public void Add(SosReport entity) => Items.Add(entity);

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(++Saves);
    }
}
