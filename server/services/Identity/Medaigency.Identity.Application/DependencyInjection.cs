using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Medaigency.Identity.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentityApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        return services
            .AddScoped<OrganizationAccess>()
            .AddScoped<IProfileService, ProfileService>()
            .AddScoped<IMemberService, MemberService>()
            .AddScoped<ITeamService, TeamService>();
    }
}
