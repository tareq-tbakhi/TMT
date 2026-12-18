using Grpc.Core;
using Medaigency.Contracts.Organizations.V1;
using Medaigency.Organizations.Application;
using Medaigency.Organizations.Domain;

namespace Medaigency.Organizations.Api;

/// <summary>gRPC contract that other services use to read organisations. The default staff policy applies.</summary>
internal sealed class OrganizationDirectoryGrpcService(IOrganizationService organizations) : OrganizationDirectory.OrganizationDirectoryBase
{
    public override async Task<OrganizationReply> GetOrganization(GetOrganizationRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.Id, out var id))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid organization id."));
        }

        var result = await organizations.GetAsync(id, context.CancellationToken);
        return result.IsSuccess
            ? new OrganizationReply
            {
                Id = result.Value.Id.ToString(),
                Name = result.Value.Name,
                Status = result.Value.Status.ToString(),
                ParentId = result.Value.ParentId?.ToString() ?? string.Empty,
            }
            : throw new RpcException(new Status(StatusCode.NotFound, "Organization not found."));
    }

    public override async Task<ApprovedOrganizations> ListApproved(ListApprovedRequest request, ServerCallContext context)
    {
        var reply = new ApprovedOrganizations();
        foreach (var organization in await organizations.ListAsync(OrganizationStatus.Approved, context.CancellationToken))
        {
            var profile = new ResponderProfile
            {
                Id = organization.Id.ToString(),
                Name = organization.Name,
                Type = organization.Type.ToString(),
                ContactName = organization.ContactName,
                ContactPhone = organization.ContactPhone,
            };
            profile.Capabilities.AddRange(organization.Capabilities.Select(c => c.ToString()));
            profile.Coverage.AddRange(organization.Coverage);
            if (organization is { Latitude: { } latitude, Longitude: { } longitude })
            {
                profile.Latitude = latitude;
                profile.Longitude = longitude;
            }

            foreach (var offering in organization.Offerings)
            {
                var item = new ResponderOffering { Capability = offering.Capability.ToString(), Description = offering.Description };
                if (offering.Capacity is { } capacity)
                {
                    item.Capacity = capacity;
                }

                profile.Offerings.Add(item);
            }

            reply.Organizations.Add(profile);
        }

        return reply;
    }
}
