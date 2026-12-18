using Medaigency.Contracts.Routing.V1;
using Medaigency.Incidents.Application;
using Medaigency.ServiceDefaults;
using Medaigency.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Medaigency.Incidents.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddIncidentsInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Incidents")
            ?? throw new InvalidOperationException("ConnectionStrings:Incidents is missing.");
        services.AddDbContextPool<IncidentsDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<IncidentsDbContext>());
        services.AddScoped<IIncidentRepository, IncidentRepository>();
        services.AddScoped<IIncidentRouter, GrpcIncidentRouter>();
        services.AddForwardingGrpcClient<IncidentRouting.IncidentRoutingClient>(configuration, "Services:Routing:Grpc");
        return services;
    }

    /// <summary>Demo mode only: creates or updates the schema at startup.</summary>
    public static async Task MigrateDatabaseAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IncidentsDbContext>().Database.MigrateAsync(cancellationToken);
    }
}
