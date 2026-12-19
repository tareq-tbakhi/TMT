using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Medaigency.Identity.Application;
using Medaigency.SharedKernel;
using Microsoft.Extensions.Options;

namespace Medaigency.Identity.Infrastructure;

/// <summary>Keycloak admin API, signed in as the identity service's own service account (client credentials).</summary>
public sealed class KeycloakAdminOptions
{
    public const string Section = "KeycloakAdmin";

    /// <summary>Keycloak's base address as this service reaches it, such as http://keycloak:8080.</summary>
    public Uri? BaseUrl { get; set; }

    public string Realm { get; set; } = "medaigency";

    public string ClientId { get; set; } = "medaigency-identity";

    public string ClientSecret { get; set; } = string.Empty;
}

/// <summary>
/// The service account's admin token, shared by every request until shortly before it expires. The process already
/// holds the client secret that mints it, and the token carries no more than that secret allows.
/// </summary>
internal sealed class KeycloakTokenCache(TimeProvider clock)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private (string Token, DateTimeOffset Until)? _current;

    public async Task<string> GetAsync(Func<CancellationToken, Task<(string Token, int ExpiresIn)>> fetch, CancellationToken cancellationToken)
    {
        if (_current is { } fresh && fresh.Until > clock.GetUtcNow())
        {
            return fresh.Token;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_current is { } again && again.Until > clock.GetUtcNow())
            {
                return again.Token;
            }

            var (token, expiresIn) = await fetch(cancellationToken);
            _current = (token, clock.GetUtcNow().AddSeconds(Math.Max(0, expiresIn - 30)));
            return token;
        }
        finally
        {
            _gate.Release();
        }
    }
}

/// <summary>
/// Creates, disables and removes Keycloak accounts, changes their role and resets their sign-in. The service account
/// holds only manage-users, view-users and view-realm. Once an operation has changed something in Keycloak, the rest of
/// it runs to the end even if the caller gives up, so an account is never left half-changed.
/// </summary>
internal sealed class KeycloakIdentityProvider(HttpClient http, IOptions<KeycloakAdminOptions> options, KeycloakTokenCache tokens) : IIdentityProvider
{
    private static readonly string[] FirstSignInActions = ["UPDATE_PASSWORD", "CONFIGURE_TOTP"];
    private readonly KeycloakAdminOptions _options = options.Value;

    private string Realm => Uri.EscapeDataString(_options.Realm);

    private static string User(string subject) => $"users/{Uri.EscapeDataString(subject)}";

    public async Task<Result<string>> CreateAccountAsync(NewAccount account, CancellationToken cancellationToken)
    {
        var token = await GetTokenAsync(cancellationToken);
        using var created = await SendAsync(HttpMethod.Post, "users", token, new
        {
            username = account.Email,
            email = account.Email,
            emailVerified = false,
            firstName = account.FirstName,
            lastName = account.LastName,
            enabled = true,
            requiredActions = FirstSignInActions,
            // Admin-only attribute (realm user profile), mapped into access tokens as org_id.
            attributes = new { organization_id = new[] { account.OrganizationId.ToString() } },
            credentials = new[] { new { type = "password", value = account.TemporaryPassword, temporary = true } },
        }, cancellationToken);
        if (created.StatusCode == HttpStatusCode.Conflict)
        {
            return Result<string>.Failure(Error.Conflict("A user with this email already exists."));
        }

        created.EnsureSuccessStatusCode();
        var subject = created.Headers.Location?.Segments[^1]
            ?? throw new InvalidOperationException("Keycloak did not return the new user's id.");
        try
        {
            var role = await GetRoleAsync(account.Role, token, CancellationToken.None);
            using var mapped = await SendAsync(HttpMethod.Post, $"{User(subject)}/role-mappings/realm", token, new[] { role }, CancellationToken.None);
            mapped.EnsureSuccessStatusCode();
        }
        catch (Exception roleError)
        {
            // An account without its role is useless and confusing: remove it, and keep the first error if that fails too.
            try
            {
                await DeleteAccountAsync(subject, CancellationToken.None);
            }
            catch (Exception deleteError)
            {
                throw new AggregateException("The role could not be given and the new account could not be removed.", roleError, deleteError);
            }

            throw;
        }

        return Result<string>.Success(subject);
    }

    public async Task DeleteAccountAsync(string subject, CancellationToken cancellationToken)
    {
        var token = await GetTokenAsync(cancellationToken);
        using var _ = await SendAsync(HttpMethod.Delete, User(subject), token, null, cancellationToken);
    }

    public async Task<AccountRoles?> GetRolesAsync(string subject, CancellationToken cancellationToken)
    {
        var token = await GetTokenAsync(cancellationToken);
        using var found = await SendAsync(HttpMethod.Get, $"{User(subject)}/role-mappings", token, null, cancellationToken);
        if (found.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        found.EnsureSuccessStatusCode();
        var mappings = await found.Content.ReadFromJsonAsync<MappingsRepresentation>(cancellationToken)
            ?? throw new InvalidOperationException("Keycloak returned no role mappings.");

        // Every account holds the realm's default composite role; it carries no organisation or platform power.
        var defaults = $"default-roles-{_options.Realm}";
        return new AccountRoles(
            [.. (mappings.RealmMappings ?? []).Select(r => r.Name).Where(name => name != defaults)],
            mappings.ClientMappings is { Count: > 0 });
    }

    public async Task SetEnabledAsync(string subject, bool enabled, CancellationToken cancellationToken)
    {
        var token = await GetTokenAsync(cancellationToken);
        using var updated = await SendAsync(HttpMethod.Put, User(subject), token, new { enabled }, cancellationToken);
        if (!enabled && updated.StatusCode == HttpStatusCode.NotFound)
        {
            // Removed from Keycloak already: there is nothing left that could sign in.
            return;
        }

        updated.EnsureSuccessStatusCode();
        if (!enabled)
        {
            // Disabling stops new sign-ins; this also ends the sessions that are open now.
            await LogoutAsync(subject, token, CancellationToken.None);
        }
    }

    public async Task ChangeRoleAsync(string subject, string oldRole, string newRole, CancellationToken cancellationToken)
    {
        var token = await GetTokenAsync(cancellationToken);
        var mappings = $"{User(subject)}/role-mappings/realm";
        var roles = await Task.WhenAll(GetRoleAsync(oldRole, token, cancellationToken), GetRoleAsync(newRole, token, cancellationToken));

        // Remove first: a failure in between leaves the account with less access, never with both roles.
        using (var removed = await SendAsync(HttpMethod.Delete, mappings, token, new[] { roles[0] }, cancellationToken))
        {
            removed.EnsureSuccessStatusCode();
        }

        using (var mapped = await SendAsync(HttpMethod.Post, mappings, token, new[] { roles[1] }, CancellationToken.None))
        {
            mapped.EnsureSuccessStatusCode();
        }

        await LogoutAsync(subject, token, CancellationToken.None);
    }

    public async Task ResetSignInAsync(string subject, string temporaryPassword, CancellationToken cancellationToken)
    {
        var token = await GetTokenAsync(cancellationToken);
        var user = User(subject);

        // Sessions end first: whoever holds the lost phone loses access before anything else changes.
        await LogoutAsync(subject, token, cancellationToken);

        using (var reset = await SendAsync(HttpMethod.Put, $"{user}/reset-password", token, new { type = "password", value = temporaryPassword, temporary = true }, CancellationToken.None))
        {
            reset.EnsureSuccessStatusCode();
        }

        using (var required = await SendAsync(HttpMethod.Put, user, token, new { requiredActions = FirstSignInActions }, CancellationToken.None))
        {
            required.EnsureSuccessStatusCode();
        }

        // Every second factor goes (authenticator, security keys, recovery codes): any may be on the lost phone.
        using var listed = await SendAsync(HttpMethod.Get, $"{user}/credentials", token, null, CancellationToken.None);
        listed.EnsureSuccessStatusCode();
        foreach (var credential in await listed.Content.ReadFromJsonAsync<CredentialRepresentation[]>(CancellationToken.None) ?? [])
        {
            if (credential.Type != "password")
            {
                using var deleted = await SendAsync(HttpMethod.Delete, $"{user}/credentials/{Uri.EscapeDataString(credential.Id)}", token, null, CancellationToken.None);
                deleted.EnsureSuccessStatusCode();
            }
        }
    }

    private async Task<RoleRepresentation> GetRoleAsync(string name, string token, CancellationToken cancellationToken)
    {
        using var found = await SendAsync(HttpMethod.Get, $"roles/{Uri.EscapeDataString(name)}", token, null, cancellationToken);
        found.EnsureSuccessStatusCode();
        return await found.Content.ReadFromJsonAsync<RoleRepresentation>(cancellationToken)
            ?? throw new InvalidOperationException($"Keycloak has no role {name}.");
    }

    private async Task LogoutAsync(string subject, string token, CancellationToken cancellationToken)
    {
        using var loggedOut = await SendAsync(HttpMethod.Post, $"{User(subject)}/logout", token, null, cancellationToken);
        loggedOut.EnsureSuccessStatusCode();
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string token, object? body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, $"admin/realms/{Realm}/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await http.SendAsync(request, cancellationToken);
    }

    private Task<string> GetTokenAsync(CancellationToken cancellationToken) => tokens.GetAsync(async ct =>
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = _options.ClientId,
            ["client_secret"] = _options.ClientSecret,
            // Keycloak's admin API accepts only tokens that carry its audience, which this scope adds.
            ["scope"] = "kc-admin-api",
        });
        using var response = await http.PostAsync($"realms/{Realm}/protocol/openid-connect/token", form, ct);
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>(ct);
        return token?.AccessToken is { } access ? (access, token.ExpiresIn) : throw new InvalidOperationException("Keycloak returned no token.");
    }, cancellationToken);

    private sealed record TokenResponse([property: JsonPropertyName("access_token")] string AccessToken, [property: JsonPropertyName("expires_in")] int ExpiresIn);

    private sealed record RoleRepresentation(string Id, string Name);

    private sealed record CredentialRepresentation(string Id, string Type);

    private sealed record MappingsRepresentation(RoleRepresentation[]? RealmMappings, Dictionary<string, System.Text.Json.JsonElement>? ClientMappings);
}
