using Medaigency.Incidents.Api;
using Medaigency.Incidents.Application;
using Medaigency.Incidents.Infrastructure;
using Medaigency.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services
    .AddIncidentsApplication()
    .AddIncidentsInfrastructure(builder.Configuration);

var app = builder.Build();
if (app.Configuration.GetValue<bool>("Demo:Enabled"))
{
    await Medaigency.Incidents.Infrastructure.DependencyInjection.MigrateDatabaseAsync(app.Services, CancellationToken.None);
}

app.UseServiceDefaults();
app.MapIncidentEndpoints();
await app.RunAsync();
