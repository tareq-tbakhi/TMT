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
/// Creates, disables and removes Keycloak accounts. The service account holds only manage-users, view-users and
/// view-realm; a fresh token is taken for each operation, as these are rare admin actions.
/// </summary>
internal sealed class KeycloakIdentityProvider(HttpClient http, IOptions<KeycloakAdminOptions> options) : IIdentityProvider
{
    private static readonly string[] FirstSignInActions = ["UPDATE_PASSWORD", "CONFIGURE_TOTP"];
    private readonly KeycloakAdminOptions _options = options.Value;

    private string Realm => Uri.EscapeDataString(_options.Realm);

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
            using var found = await SendAsync(HttpMethod.Get, $"roles/{Uri.EscapeDataString(account.Role)}", token, null, cancellationToken);
            found.EnsureSuccessStatusCode();
            var role = await found.Content.ReadFromJsonAsync<RoleRepresentation>(cancellationToken)
                ?? throw new InvalidOperationException($"Keycloak has no role {account.Role}.");
            using var mapped = await SendAsync(HttpMethod.Post, $"users/{Uri.EscapeDataString(subject)}/role-mappings/realm", token, new[] { role }, cancellationToken);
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
        using var _ = await SendAsync(HttpMethod.Delete, $"users/{Uri.EscapeDataString(subject)}", token, null, cancellationToken);
    }

    public async Task SetEnabledAsync(string subject, bool enabled, CancellationToken cancellationToken)
    {
        var token = await GetTokenAsync(cancellationToken);
        var user = $"users/{Uri.EscapeDataString(subject)}";
        using var updated = await SendAsync(HttpMethod.Put, user, token, new { enabled }, cancellationToken);
        updated.EnsureSuccessStatusCode();
        if (!enabled)
        {
            // Disabling stops new sign-ins; this also ends the sessions that are open now.
            using var loggedOut = await SendAsync(HttpMethod.Post, $"{user}/logout", token, null, cancellationToken);
            loggedOut.EnsureSuccessStatusCode();
        }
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

    private async Task<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = _options.ClientId,
            ["client_secret"] = _options.ClientSecret,
            // Keycloak's admin API accepts only tokens that carry its audience, which this scope adds.
            ["scope"] = "kc-admin-api",
        });
        using var response = await http.PostAsync($"realms/{Realm}/protocol/openid-connect/token", form, cancellationToken);
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken);
        return token?.AccessToken ?? throw new InvalidOperationException("Keycloak returned no token.");
    }

    private sealed record TokenResponse([property: JsonPropertyName("access_token")] string AccessToken);

    private sealed record RoleRepresentation(string Id, string Name);
}
