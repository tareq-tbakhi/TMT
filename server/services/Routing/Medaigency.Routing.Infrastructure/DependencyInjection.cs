using Medaigency.Contracts.Organizations.V1;
using Medaigency.Routing.Application;
using Medaigency.ServiceDefaults;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Medaigency.Routing.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddRoutingInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var rulesFile = Path.Combine(AppContext.BaseDirectory, "classification-rules.json");
        services.AddSingleton<IIncidentClassifier>(new RuleBasedClassifier(rulesFile));
        services.AddScoped<IResponderDirectory, GrpcResponderDirectory>();

        // Memory first, then Redis when it is configured (HybridCache uses the registered distributed cache as its second level).
        // The directory is one entry; the 1 MB default would stop caching it at a few hundred organisations.
        services.AddHybridCache(options => options.MaximumPayloadBytes = 16 * 1024 * 1024);
        if (configuration.GetConnectionString("Redis") is { Length: > 0 } redis)
        {
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redis;
                options.InstanceName = "medaigency:";
            });
        }

        services.AddForwardingGrpcClient<OrganizationDirectory.OrganizationDirectoryClient>(configuration, "Services:Organizations:Grpc")
            // ListApproved returns every approved organisation in one message.
            .ConfigureChannel(channel => channel.MaxReceiveMessageSize = 16 * 1024 * 1024);
        return services;
    }
}
