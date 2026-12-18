using Microsoft.Extensions.DependencyInjection;

namespace Medaigency.Audit.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddAuditApplication(this IServiceCollection services) =>
        services.AddScoped<IAuditQueryService, AuditQueryService>();
}
