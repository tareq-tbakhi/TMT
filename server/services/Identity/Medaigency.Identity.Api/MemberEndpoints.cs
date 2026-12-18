using Medaigency.Identity.Application;
using Medaigency.ServiceDefaults;
using Microsoft.AspNetCore.Mvc;

namespace Medaigency.Identity.Api;

/// <summary>
/// Users of an organisation. The role policies below are the first gate; MemberService then checks that the
/// organisation is within the caller's reach (system admin: all; organisation admin: own subtree; EOC supervisor: read).
/// </summary>
internal static class MemberEndpoints
{
    public static void MapMemberEndpoints(this IEndpointRouteBuilder app)
    {
        var users = app.MapGroup("/users")
            .WithMetadata(new RequestSizeLimitAttribute(16 * 1024))
            .RequireAuthorization(policy => policy.RequireRole(MedaigencyRoles.SystemAdmin, MedaigencyRoles.OrgAdmin, MedaigencyRoles.EocSupervisor));

        users.MapGet("/", async (Guid organizationId, IMemberService members, CancellationToken cancellationToken) =>
            (await members.ListAsync(organizationId, cancellationToken)).ToHttpResult());

        var managers = users.MapGroup("/").RequireAuthorization(policy => policy.RequireRole(MedaigencyRoles.SystemAdmin, MedaigencyRoles.OrgAdmin));

        managers.MapGet("/roles", async (Guid organizationId, IMemberService members, CancellationToken cancellationToken) =>
            (await members.AssignableRolesAsync(organizationId, cancellationToken)).ToHttpResult());

        // The answer holds the one-time password; every API response is already sent with Cache-Control: no-store.
        managers.MapPost("/", async (AddMemberCommand command, IMemberService members, CancellationToken cancellationToken) =>
        {
            var result = await members.AddAsync(command, cancellationToken);
            return result.IsSuccess ? Results.Created((string?)null, result.Value) : result.Error.ToProblem();
        });

        managers.MapPost("/{id:guid}/disable", async (Guid id, IMemberService members, CancellationToken cancellationToken) =>
            (await members.SetDisabledAsync(id, disabled: true, cancellationToken)).ToHttpResult());

        managers.MapPost("/{id:guid}/enable", async (Guid id, IMemberService members, CancellationToken cancellationToken) =>
            (await members.SetDisabledAsync(id, disabled: false, cancellationToken)).ToHttpResult());
    }
}
