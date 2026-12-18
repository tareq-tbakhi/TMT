using Medaigency.Audit.Application;
using Medaigency.Audit.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace Medaigency.Audit.UnitTests;

public sealed class AuditQueryServiceTests
{
    [Theory]
    [InlineData(null, 50)]
    [InlineData(0, 1)]
    [InlineData(10, 10)]
    [InlineData(5000, 100)]
    public async Task The_requested_count_is_defaulted_and_capped(int? requested, int expected)
    {
        var entries = new FakeEntries();
        var service = new ServiceCollection()
            .AddAuditApplication()
            .AddSingleton<IAuditRepository>(entries)
            .BuildServiceProvider()
            .GetRequiredService<IAuditQueryService>();

        await service.GetRecentAsync(requested, TestContext.Current.CancellationToken);

        Assert.Equal(expected, entries.RequestedCount);
    }

    private sealed class FakeEntries : IAuditRepository
    {
        public int RequestedCount { get; private set; }

        public Task<IReadOnlyList<AuditEntry>> GetRecentAsync(int count, CancellationToken cancellationToken)
        {
            RequestedCount = count;
            return Task.FromResult<IReadOnlyList<AuditEntry>>([]);
        }
    }
}
