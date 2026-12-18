using Microsoft.Extensions.DependencyInjection;

namespace Medaigency.SosIntake.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddSosIntakeApplication(this IServiceCollection services) =>
        services.AddScoped<ISosIntakeService, SosIntakeService>();
}
