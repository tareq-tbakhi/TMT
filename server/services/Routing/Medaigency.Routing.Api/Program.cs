using Medaigency.Routing.Api;
using Medaigency.Routing.Application;
using Medaigency.Routing.Infrastructure;
using Medaigency.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddGrpc();
builder.Services.AddAuthorizationBuilder().AddPolicy(Reporters.Policy, policy => policy.RequireRole(MedaigencyRoles.IncidentReporters));
builder.Services
    .AddRoutingApplication()
    .AddRoutingInfrastructure(builder.Configuration);

var app = builder.Build();
app.UseServiceDefaults();
app.MapGrpcService<IncidentRoutingGrpcService>();
await app.RunAsync();
