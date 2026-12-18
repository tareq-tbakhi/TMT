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
        if (!result.IsSuccess)
        {
            throw new RpcException(new Status(StatusCode.NotFound, "Organization not found."));
        }

        var reply = new OrganizationReply
        {
            Id = result.Value.Id.ToString(),
            Name = result.Value.Name,
            Status = result.Value.Status.ToString(),
            Type = result.Value.Type.ToString(),
            MaxUsers = result.Value.Permissions.MaxUsers,
            ParentId = result.Value.ParentId?.ToString() ?? string.Empty,
        };
        reply.Capabilities.AddRange(result.Value.Capabilities.Select(capability => capability.ToString()));

        // A suspended parent takes its units' admins out of play, so the whole chain must be approved.
        var chainApproved = result.Value.Status == OrganizationStatus.Approved;

        // The tree is a few levels deep; the guard stops a corrupt cycle, which then counts as not approved.
        var parent = result.Value.ParentId;
        for (; parent is { } parentId && reply.AncestorIds.Count < MaxDepth;)
        {
            reply.AncestorIds.Add(parentId.ToString());
            var parentResult = await organizations.GetAsync(parentId, context.CancellationToken);
            chainApproved &= parentResult.IsSuccess && parentResult.Value.Status == OrganizationStatus.Approved;
            parent = parentResult.IsSuccess ? parentResult.Value.ParentId : null;
        }

        reply.ChainApproved = chainApproved && parent is null;
        return reply;
    }

    private const int MaxDepth = 16;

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

            // The router reads one offering per capability: several kinds of one capability are joined and their capacities added.
            foreach (var group in organization.Offerings.GroupBy(o => o.Capability))
            {
                var item = new ResponderOffering { Capability = group.Key.ToString(), Description = string.Join("; ", group.Select(o => o.Description)) };
                if (group.Any(o => o.Capacity is not null))
                {
                    item.Capacity = (int)Math.Min(int.MaxValue, group.Sum(o => (long)(o.Capacity ?? 0)));
                }

                profile.Offerings.Add(item);
            }

            reply.Organizations.Add(profile);
        }

        return reply;
    }
}
