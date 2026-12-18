using System.Security.Claims;
using Medaigency.Organizations.Application;
using Medaigency.Organizations.Domain;
using Medaigency.ServiceDefaults;
using Microsoft.AspNetCore.Mvc;

namespace Medaigency.Organizations.Api;

/// <summary>REST endpoints of the stakeholder module. Staff read approved organisations; managers see every status.</summary>
internal static class OrganizationEndpoints
{
    private static readonly string[] Managers = [MedaigencyRoles.EocSupervisor, MedaigencyRoles.SystemAdmin];

    public static void MapOrganizationEndpoints(this IEndpointRouteBuilder app)
    {
        var organizations = app.MapGroup("/organizations").WithMetadata(new RequestSizeLimitAttribute(64 * 1024));

        organizations.MapGet("/", (OrganizationStatus? status, ClaimsPrincipal user, IOrganizationService queries, CancellationToken cancellationToken) =>
            queries.ListAsync(Managers.Any(user.IsInRole) ? status : OrganizationStatus.Approved, cancellationToken));

        // Registration: EOC Supervisor (R03) and System Administrator (R11), per FR-ADMIN-09.
        organizations.MapPost("/", async (RegisterOrganizationCommand command, ClaimsPrincipal user, IOrganizationCommands commands, CancellationToken cancellationToken) =>
            {
                var result = await commands.RegisterAsync(command, user.Subject(), cancellationToken);
                return result.IsSuccess ? Results.Created((string?)null, result.Value) : result.Error.ToProblem();
            })
            .RequireAuthorization(policy => policy.RequireRole(Managers));

        // Profile edits after registration, permissions included: the platform side only.
        organizations.MapPut("/{id:guid}", async (Guid id, RegisterOrganizationCommand command, ClaimsPrincipal user, IOrganizationCommands commands, CancellationToken cancellationToken) =>
                (await commands.UpdateAsync(id, command, user.Subject(), cancellationToken)).ToHttpResult())
            .RequireAuthorization(policy => policy.RequireRole(Managers));

        // Status decisions: EOC Supervisor (R03) only.
        var decisions = organizations.MapGroup("/{id:guid}").RequireAuthorization(policy => policy.RequireRole(MedaigencyRoles.EocSupervisor));

        decisions.MapPost("/approve", async (Guid id, ClaimsPrincipal user, IOrganizationCommands commands, CancellationToken cancellationToken) =>
            (await commands.ApproveAsync(id, user.Subject(), cancellationToken)).ToHttpResult());

        decisions.MapPost("/reject", async (Guid id, DecisionCommand command, ClaimsPrincipal user, IOrganizationCommands commands, CancellationToken cancellationToken) =>
            (await commands.RejectAsync(id, command, user.Subject(), cancellationToken)).ToHttpResult());

        decisions.MapPost("/suspend", async (Guid id, DecisionCommand command, ClaimsPrincipal user, IOrganizationCommands commands, CancellationToken cancellationToken) =>
            (await commands.SuspendAsync(id, command, user.Subject(), cancellationToken)).ToHttpResult());

        decisions.MapPost("/reinstate", async (Guid id, ClaimsPrincipal user, IOrganizationCommands commands, CancellationToken cancellationToken) =>
            (await commands.ReinstateAsync(id, user.Subject(), cancellationToken)).ToHttpResult());
    }

    /// <summary>Lookups: every staff member reads the active ones; the System Administrator also sees retired ones and keeps them.</summary>
    public static void MapLookupEndpoints(this IEndpointRouteBuilder app)
    {
        var lookups = app.MapGroup("/lookups").WithMetadata(new RequestSizeLimitAttribute(4 * 1024));

        lookups.MapGet("/", (bool? all, ClaimsPrincipal user, ILookupService service, CancellationToken cancellationToken) =>
            service.ListAsync(all == true && user.IsInRole(MedaigencyRoles.SystemAdmin), cancellationToken));

        var admin = lookups.MapGroup("/").RequireAuthorization(policy => policy.RequireRole(MedaigencyRoles.SystemAdmin));

        admin.MapPost("/", async (CreateLookupCommand command, ILookupService service, CancellationToken cancellationToken) =>
        {
            var result = await service.CreateAsync(command, cancellationToken);
            return result.IsSuccess ? Results.Created((string?)null, result.Value) : result.Error.ToProblem();
        });

        admin.MapPut("/{id:guid}", async (Guid id, UpdateLookupCommand command, ILookupService service, CancellationToken cancellationToken) =>
            (await service.UpdateAsync(id, command, cancellationToken)).ToHttpResult());
    }

    /// <summary>Keycloak subject of the signed-in caller. Authorization has already required a valid token.</summary>
    private static string Subject(this ClaimsPrincipal user) =>
        user.FindFirst("sub")?.Value ?? throw new InvalidOperationException("The access token has no subject.");
}
