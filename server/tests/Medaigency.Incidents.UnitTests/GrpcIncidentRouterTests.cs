using Grpc.Core;
using Medaigency.Contracts.Routing.V1;
using Medaigency.Incidents.Domain;
using Medaigency.Incidents.Infrastructure;
using Medaigency.SharedKernel;
using Microsoft.Extensions.Logging.Abstractions;

namespace Medaigency.Incidents.UnitTests;

public sealed class GrpcIncidentRouterTests
{
    [Fact]
    public async Task Maps_the_reply_and_ranks_each_capability_from_one()
    {
        var reply = new RouteReply
        {
            Classification = new Classification { IncidentType = "fire", Severity = "Critical", Confidence = 0.75, Model = "simulation-v1" },
            Governorate = "nablus",
            Routes =
            {
                new CapabilityRoute { Capability = "FireAndRescue", Candidates = { Org("Civil Defence Nablus", 95), Org("Nablus Fire", 90) } },
                new CapabilityRoute { Capability = "AmbulanceTransport", Candidates = { Org("PRCS EMS Nablus", 98) } },
            },
        };

        var decision = (await Route(new FakeClient(reply))).Value!;

        Assert.Equal(Severity.Critical, decision.Severity);
        Assert.Equal("nablus", decision.Governorate);
        Assert.Equal([1, 2, 1], decision.Proposals.Select(p => p.Rank));
        Assert.Contains("\"incidentType\": \"fire\"", decision.Json);
    }

    [Theory]
    [InlineData(StatusCode.Unavailable)]
    [InlineData(StatusCode.DeadlineExceeded)]
    [InlineData(StatusCode.Unknown)]
    [InlineData(StatusCode.PermissionDenied)]
    public async Task Keeps_the_report_unscored_when_the_router_fails(StatusCode status)
    {
        var result = await Route(new FakeClient(new RpcException(new Status(status, "router failed"))));

        Assert.True(result.IsSuccess);
        Assert.Equal("unavailable", result.Value!.Model);
        Assert.True(result.Value.NeedsReview);
    }

    [Fact]
    public async Task Rejected_input_is_a_validation_error()
    {
        var result = await Route(new FakeClient(new RpcException(new Status(StatusCode.InvalidArgument, "too long"))));

        Assert.Equal(Error.ValidationCode, result.Error?.Code);
    }

    private static Task<Result<RoutingDecision>> Route(FakeClient client) =>
        new GrpcIncidentRouter(client, NullLogger<GrpcIncidentRouter>.Instance).RouteAsync("text", 32.22, 35.26, TestContext.Current.CancellationToken);

    private static Candidate Org(string name, int score) => new() { OrganizationId = Guid.NewGuid().ToString(), Name = name, Score = score };

    private sealed class FakeClient : IncidentRouting.IncidentRoutingClient
    {
        private readonly Task<RouteReply> _reply;

        public FakeClient(RouteReply reply) => _reply = Task.FromResult(reply);

        public FakeClient(RpcException failure) => _reply = Task.FromException<RouteReply>(failure);

        public override AsyncUnaryCall<RouteReply> RouteAsync(RouteRequest request, Metadata? headers = null, DateTime? deadline = null, CancellationToken cancellationToken = default) =>
            new(_reply, Task.FromResult(new Metadata()), () => Status.DefaultSuccess, () => new Metadata(), () => { });
    }
}
