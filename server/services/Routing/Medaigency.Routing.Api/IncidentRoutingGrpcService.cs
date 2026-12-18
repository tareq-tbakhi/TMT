using Grpc.Core;
using Medaigency.Contracts.Routing.V1;
using Medaigency.Routing.Application;
using Medaigency.SharedKernel;
using Microsoft.AspNetCore.Authorization;

namespace Medaigency.Routing.Api;

/// <summary>gRPC contract the Incidents service calls with the reporter's token.</summary>
[Authorize(Policy = Reporters.Policy)]
internal sealed class IncidentRoutingGrpcService(IIncidentRouter router) : IncidentRouting.IncidentRoutingBase
{
    public override async Task<RouteReply> Route(RouteRequest request, ServerCallContext context)
    {
        var result = await router.RouteAsync(new(request.Text, request.Latitude, request.Longitude), context.CancellationToken);
        if (!result.IsSuccess)
        {
            throw new RpcException(new Status(result.Error.Code == Error.ValidationCode ? StatusCode.InvalidArgument : StatusCode.Internal, result.Error.Message));
        }

        var value = result.Value;
        var reply = new RouteReply
        {
            Governorate = value.Governorate,
            Classification = new Classification
            {
                IncidentType = value.Classification.IncidentType,
                Severity = value.Classification.Severity.ToString(),
                Confidence = value.Classification.Confidence,
                NeedsReview = value.Classification.NeedsReview,
                Model = value.Classification.Model,
            },
        };
        reply.Classification.NeededCapabilities.AddRange(value.Classification.NeededCapabilities);
        reply.Classification.MatchedTerms.AddRange(value.Classification.MatchedTerms);
        foreach (var route in value.Routes)
        {
            var item = new CapabilityRoute { Capability = route.Capability };
            foreach (var c in route.Candidates)
            {
                var candidate = new Candidate
                {
                    OrganizationId = c.OrganizationId.ToString(),
                    Name = c.Name,
                    Type = c.Type,
                    Score = c.Score,
                    CoversArea = c.CoversArea,
                    Offering = c.Offering?.Description ?? string.Empty,
                    ContactName = c.ContactName,
                    ContactPhone = c.ContactPhone,
                };
                if (c.DistanceKm is { } distance)
                {
                    candidate.DistanceKm = distance;
                }

                if (c.Offering?.Capacity is { } capacity)
                {
                    candidate.Capacity = capacity;
                }

                candidate.Reasons.AddRange(c.Reasons.Select(r => new Reason { Code = r.Code, Value = r.Value ?? string.Empty }));
                item.Candidates.Add(candidate);
            }

            reply.Routes.Add(item);
        }

        return reply;
    }
}
