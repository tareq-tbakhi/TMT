using Medaigency.Organizations.Api;
using Medaigency.Organizations.Application;
using Medaigency.Organizations.Infrastructure;
using Medaigency.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddGrpc();
builder.Services
    .AddOrganizationsApplication()
    .AddOrganizationsInfrastructure(builder.Configuration);

var app = builder.Build();
if (app.Configuration.GetValue<bool>("Demo:Enabled"))
{
    // Demo mode only (docker compose demo): create the schema and load the demo organisations.
    await DemoSeed.MigrateAsync(app.Services, CancellationToken.None);
    await DemoSeed.SeedAsync(app.Services, Path.Combine(AppContext.BaseDirectory, "seed", "demo-organizations.json"), CancellationToken.None);
}

app.UseServiceDefaults();
app.MapOrganizationEndpoints();
app.MapLookupEndpoints();
app.MapGrpcService<OrganizationDirectoryGrpcService>();
await app.RunAsync();
