using Medaigency.Audit.Application;
using Medaigency.Audit.Infrastructure;
using Medaigency.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services
    .AddAuditApplication()
    .AddAuditInfrastructure(builder.Configuration);

var app = builder.Build();
if (app.Configuration.GetValue<bool>("Demo:Enabled"))
{
    await Medaigency.Audit.Infrastructure.DependencyInjection.MigrateDatabaseAsync(app.Services, CancellationToken.None);
}

app.UseServiceDefaults();

// Audit logs are for the ethics reviewer (R12) only: whoever grants access (the system administrator) never audits it.
app.MapGet("/audit/recent", (int? count, IAuditQueryService audit, CancellationToken cancellationToken) =>
        audit.GetRecentAsync(count, cancellationToken))
    .RequireAuthorization(policy => policy.RequireRole(MedaigencyRoles.EthicsReviewer));

await app.RunAsync();
