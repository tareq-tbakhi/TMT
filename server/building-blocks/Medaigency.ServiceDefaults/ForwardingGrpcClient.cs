using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Medaigency.ServiceDefaults;

/// <summary>gRPC clients between services. Each call carries the caller's token, so the called service applies its own role policy.</summary>
public static class ForwardingGrpcClient
{
    /// <summary>Setting that allows tokens over plain HTTP to a single-label host name (a compose service name). Off unless set.</summary>
    public const string AllowPrivateNamesKey = "Grpc:AllowInsecurePrivateNames";

    /// <param name="services">The service collection.</param>
    /// <param name="configuration">Configuration holding the address.</param>
    /// <param name="addressKey">Key of the called service's address, such as "Services:Routing:Grpc".</param>
    public static IHttpClientBuilder AddForwardingGrpcClient<TClient>(this IServiceCollection services, IConfiguration configuration, string addressKey)
        where TClient : class
    {
        var address = new Uri(configuration[addressKey] ?? throw new InvalidOperationException($"{addressKey} is missing."));
        var allowInsecure = AllowsTokenOverHttp(address, configuration.GetValue<bool>(AllowPrivateNamesKey));
        services.AddHttpContextAccessor();
        return services
            .AddGrpcClient<TClient>(options => options.Address = address)
            .AddCallCredentials((_, metadata, provider) =>
            {
                var authorization = provider.GetRequiredService<IHttpContextAccessor>().HttpContext?.Request.Headers.Authorization.ToString();
                if (!string.IsNullOrEmpty(authorization))
                {
                    metadata.Add("Authorization", authorization);
                }

                return Task.CompletedTask;
            })
            .ConfigureChannel(channel => channel.UnsafeUseInsecureChannelCallCredentials = allowInsecure);
    }

    /// <summary>
    /// Tokens and secrets go over plain HTTP only to this machine or, when allowed, to a single-label DNS name on the compose network.
    /// IP literals and dotted names never qualify; everything else must use https.
    /// </summary>
    public static bool AllowsTokenOverHttp(Uri address, bool allowPrivateNames) =>
        address.IsLoopback
        || (allowPrivateNames && address.Scheme == Uri.UriSchemeHttp && address.HostNameType == UriHostNameType.Dns && !address.Host.Contains('.'));
}
