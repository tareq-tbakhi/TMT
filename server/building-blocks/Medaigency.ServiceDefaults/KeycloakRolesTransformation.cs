using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;

namespace Medaigency.ServiceDefaults;

/// <summary>Maps Keycloak realm roles (realm_access.roles in the signed token) to role claims, so RequireRole works.</summary>
internal sealed class KeycloakRolesTransformation : IClaimsTransformation
{
    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity is ClaimsIdentity { IsAuthenticated: true } identity
            && !identity.HasClaim(claim => claim.Type == identity.RoleClaimType)
            && identity.FindFirst("realm_access")?.Value is { } realmAccess)
        {
            using var document = JsonDocument.Parse(realmAccess);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("roles", out var roles)
                && roles.ValueKind == JsonValueKind.Array)
            {
                foreach (var role in roles.EnumerateArray())
                {
                    if (role.ValueKind == JsonValueKind.String && role.GetString() is { } name)
                    {
                        identity.AddClaim(new Claim(identity.RoleClaimType, name));
                    }
                }
            }
        }

        return Task.FromResult(principal);
    }
}
