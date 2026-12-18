using Microsoft.Extensions.DependencyInjection;

namespace Medaigency.Routing.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddRoutingApplication(this IServiceCollection services) =>
        services.AddScoped<IIncidentRouter, IncidentRouter>();
}
