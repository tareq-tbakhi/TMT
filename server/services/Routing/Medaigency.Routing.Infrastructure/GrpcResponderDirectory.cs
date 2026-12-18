using System.ComponentModel;
using Medaigency.Contracts.Organizations.V1;
using Medaigency.Routing.Application;
using Microsoft.Extensions.Caching.Hybrid;
using ResponderOffering = Medaigency.Routing.Domain.ResponderOffering;
using ResponderProfile = Medaigency.Routing.Domain.ResponderProfile;

namespace Medaigency.Routing.Infrastructure;

/// <summary>
/// Approved organisations from the Organizations service, cached in memory and in Redis (HybridCache) for a minute,
/// so routing a burst of reports costs one gRPC call. Every staff member may see approved organisations, so one shared entry is safe.
/// </summary>
internal sealed class GrpcResponderDirectory(OrganizationDirectory.OrganizationDirectoryClient client, HybridCache cache) : IResponderDirectory
{
    private const string CacheKey = "routing:responders:approved:v2";
    private static readonly HybridCacheEntryOptions Entry = new() { Expiration = TimeSpan.FromSeconds(60), LocalCacheExpiration = TimeSpan.FromSeconds(30) };

    public async Task<IReadOnlyList<ResponderProfile>> GetApprovedAsync(CancellationToken cancellationToken) =>
        (await cache.GetOrCreateAsync(CacheKey, (client, caller: ExecutionContext.Capture()), LoadAsCallerAsync, Entry, cancellationToken: cancellationToken)).Organizations;

    /// <summary>
    /// HybridCache runs the factory on a pool thread without the request's execution context, where the forwarding client
    /// finds no token (Organizations then answers 401). Running it in the caller's context forwards the caller's token.
    /// </summary>
    private static ValueTask<ApprovedResponders> LoadAsCallerAsync(
        (OrganizationDirectory.OrganizationDirectoryClient Client, ExecutionContext? Caller) state, CancellationToken cancellationToken)
    {
        if (state.Caller is null)
        {
            return LoadAsync(state.Client, cancellationToken);
        }

        ValueTask<ApprovedResponders> load = default;
        ExecutionContext.Run(state.Caller, _ => load = LoadAsync(state.Client, cancellationToken), null);
        return load;
    }

    private static async ValueTask<ApprovedResponders> LoadAsync(OrganizationDirectory.OrganizationDirectoryClient client, CancellationToken cancellationToken)
    {
        var reply = await client.ListApprovedAsync(new ListApprovedRequest(), deadline: DateTime.UtcNow.AddSeconds(3), cancellationToken: cancellationToken);
        return new(
        [
            .. reply.Organizations.Select(o => new ResponderProfile(
                Guid.Parse(o.Id),
                o.Name,
                o.Type,
                [.. o.Capabilities],
                [.. o.Coverage],
                o.HasLatitude ? o.Latitude : null,
                o.HasLongitude ? o.Longitude : null,
                [.. o.Offerings.Select(f => new ResponderOffering(f.Capability, f.Description, f.HasCapacity ? f.Capacity : null))],
                o.ContactName,
                o.ContactPhone)),
        ]);
    }
}

/// <summary>Never changed after loading, so HybridCache hands out the same instance from memory instead of deserialising it per report.</summary>
[ImmutableObject(true)]
internal sealed record ApprovedResponders(ResponderProfile[] Organizations);
