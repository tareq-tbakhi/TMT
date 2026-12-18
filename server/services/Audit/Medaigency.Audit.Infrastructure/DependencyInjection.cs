using Medaigency.Audit.Application;
using Medaigency.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Medaigency.Audit.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddAuditInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Audit")
            ?? throw new InvalidOperationException("ConnectionStrings:Audit is missing.");
        services.AddDbContextPool<AuditDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<AuditDbContext>());
        services.AddScoped<IAuditRepository, AuditRepository>();
        return services;
    }

    /// <summary>Demo mode only: creates or updates the schema at startup.</summary>
    public static async Task MigrateDatabaseAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AuditDbContext>().Database.MigrateAsync(cancellationToken);
    }
}
