using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Medaigency.Incidents.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddIncidentsApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        return services
            .AddScoped<IIncidentQueries, IncidentQueries>()
            .AddScoped<IIncidentCommands, IncidentCommands>();
    }
}
