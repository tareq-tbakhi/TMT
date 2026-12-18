using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Medaigency.Organizations.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddOrganizationsApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        return services
            .AddScoped<IOrganizationService, OrganizationService>()
            .AddScoped<IOrganizationCommands, OrganizationCommands>()
            .AddScoped<ILookupService, LookupService>();
    }
}
