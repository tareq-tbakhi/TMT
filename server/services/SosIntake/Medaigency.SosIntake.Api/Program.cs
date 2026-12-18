using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Medaigency.ServiceDefaults;
using Medaigency.SosIntake.Application;
using Medaigency.SosIntake.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services
    .AddSosIntakeApplication()
    .AddSosIntakeInfrastructure(builder.Configuration);

var app = builder.Build();
if (app.Configuration.GetValue<bool>("Demo:Enabled"))
{
    await Medaigency.SosIntake.Infrastructure.DependencyInjection.MigrateDatabaseAsync(app.Services, CancellationToken.None);
}

app.UseServiceDefaults();

// Any signed-in user, citizens included. Anonymous SOS comes later, together with abuse controls.
app.MapPost("/sos", async (SubmitSosCommand command, ClaimsPrincipal user, ISosIntakeService sos, CancellationToken cancellationToken) =>
    {
        if (user.FindFirstValue("sub") is not { } subject)
        {
            return Results.Unauthorized();
        }

        var result = await sos.SubmitAsync(subject, command, cancellationToken);
        return result.IsSuccess ? Results.Accepted(value: new { id = result.Value }) : result.Error.ToProblem();
    })
    .RequireAuthorization(policy => policy.RequireAuthenticatedUser())
    .WithMetadata(new RequestSizeLimitAttribute(16 * 1024));

await app.RunAsync();
