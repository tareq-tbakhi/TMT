using Grpc.Core;
using Medaigency.Contracts.Organizations.V1;
using Medaigency.Routing.Infrastructure;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;

namespace Medaigency.Routing.UnitTests;

public sealed class GrpcResponderDirectoryTests
{
    /// <summary>Stands in for the request context that holds the caller's token.</summary>
    private static readonly AsyncLocal<string?> Caller = new();

    [Fact]
    public async Task The_directory_loads_in_the_callers_context_so_the_token_is_forwarded()
    {
        using var provider = new ServiceCollection().AddHybridCache().Services.BuildServiceProvider();
        var client = new RecordingClient();
        Caller.Value = "Bearer caller-token";
        using var cancellation = new CancellationTokenSource();

        await new GrpcResponderDirectory(client, provider.GetRequiredService<HybridCache>()).GetApprovedAsync(cancellation.Token);

        Assert.Equal("Bearer caller-token", client.SeenCaller);
    }

    private sealed class RecordingClient : OrganizationDirectory.OrganizationDirectoryClient
    {
        public string? SeenCaller { get; private set; }

        public override AsyncUnaryCall<ApprovedOrganizations> ListApprovedAsync(ListApprovedRequest request, Metadata headers = null!, DateTime? deadline = null, CancellationToken cancellationToken = default)
        {
            SeenCaller = Caller.Value;
            return new(Task.FromResult(new ApprovedOrganizations()), Task.FromResult(new Metadata()), () => Status.DefaultSuccess, () => [], () => { });
        }
    }
}
