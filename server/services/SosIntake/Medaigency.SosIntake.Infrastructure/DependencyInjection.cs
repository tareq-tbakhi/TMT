using Medaigency.SosIntake.Application;
using Medaigency.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Medaigency.SosIntake.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddSosIntakeInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("SosIntake")
            ?? throw new InvalidOperationException("ConnectionStrings:SosIntake is missing.");
        services.AddDbContextPool<SosIntakeDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<SosIntakeDbContext>());
        services.AddScoped<ISosReportRepository, SosReportRepository>();
        return services;
    }

    /// <summary>Demo mode only: creates or updates the schema at startup.</summary>
    public static async Task MigrateDatabaseAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SosIntakeDbContext>().Database.MigrateAsync(cancellationToken);
    }
}
