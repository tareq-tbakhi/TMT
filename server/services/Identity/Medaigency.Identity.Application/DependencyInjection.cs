using Microsoft.Extensions.DependencyInjection;

namespace Medaigency.Identity.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentityApplication(this IServiceCollection services) =>
        services.AddScoped<IProfileService, ProfileService>();
}
