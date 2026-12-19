using Medaigency.Contracts.Organizations.V1;
using Medaigency.Identity.Application;
using Medaigency.ServiceDefaults;
using Medaigency.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Medaigency.Identity.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentityInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Identity")
            ?? throw new InvalidOperationException("ConnectionStrings:Identity is missing.");
        services.AddDbContextPool<IdentityServiceDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<IdentityServiceDbContext>());
        services.AddScoped<IUserProfileRepository, UserProfileRepository>();
        services.AddScoped<IFieldTeamRepository, FieldTeamRepository>();
        services.AddHostedService<AccountExpiryJob>();
        services.AddScoped<IOrganizationDirectory, GrpcOrganizationDirectory>();
        services.AddForwardingGrpcClient<OrganizationDirectory.OrganizationDirectoryClient>(configuration, "Services:Organizations:Grpc");

        var keycloak = configuration.GetSection(KeycloakAdminOptions.Section);
        services.Configure<KeycloakAdminOptions>(keycloak);
        var baseUrl = keycloak.GetValue<Uri>(nameof(KeycloakAdminOptions.BaseUrl))
            ?? throw new InvalidOperationException($"{KeycloakAdminOptions.Section}:BaseUrl is missing.");
        if (baseUrl.Scheme != Uri.UriSchemeHttps
            && !ForwardingGrpcClient.AllowsTokenOverHttp(baseUrl, configuration.GetValue<bool>(ForwardingGrpcClient.AllowPrivateNamesKey)))
        {
            throw new InvalidOperationException($"{KeycloakAdminOptions.Section}:BaseUrl must use https: the client secret and admin tokens go over it.");
        }

        services.AddSingleton<KeycloakTokenCache>();
        services.AddHttpClient<IIdentityProvider, KeycloakIdentityProvider>(client =>
        {
            client.BaseAddress = new Uri(baseUrl.AbsoluteUri.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(10);
        });
        return services;
    }

    /// <summary>Demo mode only: creates or updates the schema at startup.</summary>
    public static async Task MigrateDatabaseAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IdentityServiceDbContext>().Database.MigrateAsync(cancellationToken);
    }
}
