using System.Security.Claims;
using Medaigency.Organizations.Application;
using Medaigency.Organizations.Domain;
using Medaigency.ServiceDefaults;
using Medaigency.SharedKernel;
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

        // The platform's review queue: pending registrations and waiting change requests, in full.
        organizations.MapGet("/review", (IOrganizationService queries, CancellationToken cancellationToken) => queries.ListForReviewAsync(cancellationToken))
            .RequireAuthorization(policy => policy.RequireRole(Managers));

        // One profile: in full for the platform and for the organisation's own admin; others see an approved
        // organisation without its extra contacts, vetting data, permissions or requests.
        organizations.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal user, IOrganizationService queries, CancellationToken cancellationToken) =>
        {
            var result = await queries.GetAsync(id, cancellationToken);
            if (!result.IsSuccess)
            {
                return result.Error.ToProblem();
            }

            var full = Managers.Any(user.IsInRole)
                || (user.IsInRole(MedaigencyRoles.OrgAdmin) && user.Organization() is { } root && await queries.IsWithinAsync(id, root, cancellationToken));
            return full ? Results.Ok(result.Value)
                : result.Value.Status == OrganizationStatus.Approved ? Results.Ok(result.Value.Public())
                : Error.NotFound.ToProblem();
        });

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

        // The stakeholder's own workspace: an organisation admin, for its organisation and the units below it.
        var own = organizations.MapGroup("/").RequireAuthorization(policy => policy.RequireRole(MedaigencyRoles.OrgAdmin));

        own.MapGet("/mine", async (ClaimsPrincipal user, IOrganizationService queries, CancellationToken cancellationToken) =>
            user.Organization() is { } organization ? Results.Ok(await queries.ListWithinAsync(organization, cancellationToken)) : Results.Ok(Array.Empty<OrganizationDto>()));

        own.MapPut("/{id:guid}/profile", async (Guid id, RegisterOrganizationCommand command, ClaimsPrincipal user, IOrganizationCommands commands, CancellationToken cancellationToken) =>
            user.Organization() is { } organization
                ? (await commands.UpdateOwnAsync(id, command, user.Subject(), organization, cancellationToken)).ToHttpResult()
                : Error.NotFound.ToProblem());

        // Status decisions: EOC Supervisor (R03) only.
        var decisions = organizations.MapGroup("/{id:guid}").RequireAuthorization(policy => policy.RequireRole(MedaigencyRoles.EocSupervisor));

        decisions.MapPost("/approve", async (Guid id, ClaimsPrincipal user, IOrganizationCommands commands, CancellationToken cancellationToken) =>
            (await commands.ApproveAsync(id, user.Subject(), cancellationToken)).ToHttpResult());

        decisions.MapPost("/reject", async (Guid id, DecisionCommand command, ClaimsPrincipal user, IOrganizationCommands commands, CancellationToken cancellationToken) =>
            (await commands.RejectAsync(id, command, user.Subject(), cancellationToken)).ToHttpResult());

        decisions.MapPost("/suspend", async (Guid id, DecisionCommand command, ClaimsPrincipal user, IOrganizationCommands commands, CancellationToken cancellationToken) =>
            (await commands.SuspendAsync(id, command, user.Subject(), cancellationToken)).ToHttpResult());

        decisions.MapPost("/changes/approve", async (Guid id, ClaimsPrincipal user, IOrganizationCommands commands, CancellationToken cancellationToken) =>
            (await commands.ApproveChangeAsync(id, user.Subject(), cancellationToken)).ToHttpResult());

        decisions.MapPost("/changes/reject", async (Guid id, DecisionCommand command, ClaimsPrincipal user, IOrganizationCommands commands, CancellationToken cancellationToken) =>
            (await commands.RejectChangeAsync(id, command, user.Subject(), cancellationToken)).ToHttpResult());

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

    /// <summary>The caller's organisation: the org_id claim Keycloak adds from the admin-only organization_id attribute.</summary>
    private static Guid? Organization(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirst("org_id")?.Value, out var id) ? id : null;

    /// <summary>Keycloak subject of the signed-in caller. Authorization has already required a valid token.</summary>
    private static string Subject(this ClaimsPrincipal user) =>
        user.FindFirst("sub")?.Value ?? throw new InvalidOperationException("The access token has no subject.");
}
