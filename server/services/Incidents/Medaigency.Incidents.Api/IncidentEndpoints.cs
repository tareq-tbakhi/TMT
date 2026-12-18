using System.Security.Claims;
using Medaigency.Incidents.Application;
using Medaigency.Incidents.Domain;
using Medaigency.ServiceDefaults;
using Microsoft.AspNetCore.Mvc;

namespace Medaigency.Incidents.Api;

/// <summary>REST endpoints for incidents. Staff read; reporters report; coordinators request organisations, close and cancel.</summary>
internal static class IncidentEndpoints
{
    public static void MapIncidentEndpoints(this IEndpointRouteBuilder app)
    {
        var incidents = app.MapGroup("/incidents").WithMetadata(new RequestSizeLimitAttribute(16 * 1024));

        incidents.MapGet("/", (IncidentStatus? status, Guid? organizationId, IIncidentQueries queries, CancellationToken cancellationToken) =>
            queries.ListAsync(status, organizationId, cancellationToken));

        incidents.MapGet("/{id:guid}", async (Guid id, IIncidentQueries queries, CancellationToken cancellationToken) =>
            (await queries.GetAsync(id, cancellationToken)).ToHttpResult());

        incidents.MapPost("/", async (ReportIncidentCommand command, ClaimsPrincipal user, IIncidentCommands commands, CancellationToken cancellationToken) =>
            {
                var result = await commands.ReportAsync(command, user.Subject(), cancellationToken);
                return result.IsSuccess ? Results.Created((string?)null, result.Value) : result.Error.ToProblem();
            })
            .RequireAuthorization(policy => policy.RequireRole(MedaigencyRoles.IncidentReporters));

        var decisions = incidents.MapGroup("/{id:guid}").RequireAuthorization(policy => policy.RequireRole(MedaigencyRoles.IncidentCoordinators));

        decisions.MapPost("/assignments/{assignmentId:guid}/request", async (Guid id, Guid assignmentId, ClaimsPrincipal user, IIncidentCommands commands, CancellationToken cancellationToken) =>
            (await commands.RequestAssignmentAsync(id, assignmentId, user.Subject(), cancellationToken)).ToHttpResult());

        decisions.MapPost("/close", async (Guid id, ClaimsPrincipal user, IIncidentCommands commands, CancellationToken cancellationToken) =>
            (await commands.CloseAsync(id, user.Subject(), cancellationToken)).ToHttpResult());

        decisions.MapPost("/cancel", async (Guid id, CancelIncidentCommand command, ClaimsPrincipal user, IIncidentCommands commands, CancellationToken cancellationToken) =>
            (await commands.CancelAsync(id, command, user.Subject(), cancellationToken)).ToHttpResult());
    }

    /// <summary>Keycloak subject of the signed-in caller. Authorization has already required a valid token.</summary>
    private static string Subject(this ClaimsPrincipal user) =>
        user.FindFirst("sub")?.Value ?? throw new InvalidOperationException("The access token has no subject.");
}
