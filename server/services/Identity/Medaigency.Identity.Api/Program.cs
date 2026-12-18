using Medaigency.Identity.Api;
using Medaigency.Identity.Application;
using Medaigency.Identity.Infrastructure;
using Medaigency.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services
    .AddIdentityApplication()
    .AddIdentityInfrastructure(builder.Configuration)
    .AddScoped<ICurrentUser, HttpCurrentUser>();

var app = builder.Build();
if (app.Configuration.GetValue<bool>("Demo:Enabled"))
{
    await Medaigency.Identity.Infrastructure.DependencyInjection.MigrateDatabaseAsync(app.Services, CancellationToken.None);
}

app.UseServiceDefaults();

app.MapGet("/me", (IProfileService profiles, CancellationToken cancellationToken) =>
    profiles.GetMyProfileAsync(cancellationToken));
app.MapMemberEndpoints();

await app.RunAsync();
