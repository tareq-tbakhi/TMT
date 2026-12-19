using System.Net;
using System.Text.Json;
using Medaigency.Identity.Application;
using Medaigency.Identity.Infrastructure;
using Microsoft.Extensions.Options;

namespace Medaigency.Identity.UnitTests;

public sealed class KeycloakIdentityProviderTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_new_account_must_change_its_password_and_set_up_an_authenticator()
    {
        var keycloak = new FakeKeycloak();
        var result = await Provider(keycloak).CreateAccountAsync(new("a@b.ps", "A", "B", "decision-maker", "Temp-Password-16", Guid.Empty), Ct);

        Assert.Equal("new-id", result.Value);
        using var user = JsonDocument.Parse(keycloak.Bodies["POST /admin/realms/medaigency/users"]);
        Assert.Equal(["UPDATE_PASSWORD", "CONFIGURE_TOTP"], user.RootElement.GetProperty("requiredActions").EnumerateArray().Select(a => a.GetString()));
        Assert.True(user.RootElement.GetProperty("credentials")[0].GetProperty("temporary").GetBoolean());
        Assert.Equal(Guid.Empty.ToString(), user.RootElement.GetProperty("attributes").GetProperty("organization_id")[0].GetString());
        Assert.Contains("POST /admin/realms/medaigency/users/new-id/role-mappings/realm", keycloak.Bodies.Keys);
        Assert.All(keycloak.AdminCalls, call => Assert.Equal("Bearer admin-token", call));
    }

    [Fact]
    public async Task A_taken_email_comes_back_as_a_conflict()
    {
        var keycloak = new FakeKeycloak { CreateStatus = HttpStatusCode.Conflict };

        var result = await Provider(keycloak).CreateAccountAsync(new("a@b.ps", "A", "B", "decision-maker", "x", Guid.Empty), Ct);

        Assert.Equal("conflict", result.Error?.Code);
    }

    [Fact]
    public async Task An_account_whose_role_cannot_be_given_is_removed()
    {
        var keycloak = new FakeKeycloak { RoleStatus = HttpStatusCode.NotFound };

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            Provider(keycloak).CreateAccountAsync(new("a@b.ps", "A", "B", "no-such-role", "x", Guid.Empty), Ct));

        Assert.Contains("DELETE /admin/realms/medaigency/users/new-id", keycloak.Bodies.Keys);
    }

    [Fact]
    public async Task Disabling_also_ends_open_sessions()
    {
        var keycloak = new FakeKeycloak();

        await Provider(keycloak).SetEnabledAsync("u-1", enabled: false, Ct);

        Assert.Contains("PUT /admin/realms/medaigency/users/u-1", keycloak.Bodies.Keys);
        Assert.Contains("POST /admin/realms/medaigency/users/u-1/logout", keycloak.Bodies.Keys);
    }

    [Fact]
    public async Task A_reset_ends_the_sessions_first_and_removes_every_second_factor()
    {
        var keycloak = new FakeKeycloak
        {
            Credentials = """[{"id":"p1","type":"password"},{"id":"o1","type":"otp"},{"id":"w1","type":"webauthn"},{"id":"r1","type":"recovery-authn-codes"}]""",
        };

        await Provider(keycloak).ResetSignInAsync("u-1", "Temp-Password-16", Ct);

        Assert.Equal("POST /admin/realms/medaigency/users/u-1/logout", keycloak.Order[0]);
        Assert.Equal(
            ["DELETE /admin/realms/medaigency/users/u-1/credentials/o1", "DELETE /admin/realms/medaigency/users/u-1/credentials/w1", "DELETE /admin/realms/medaigency/users/u-1/credentials/r1"],
            keycloak.Order.Where(call => call.StartsWith("DELETE", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Roles_held_in_keycloak_leave_out_the_default_set_and_flag_client_roles()
    {
        var keycloak = new FakeKeycloak
        {
            Mappings = """{"realmMappings":[{"id":"d","name":"default-roles-medaigency"},{"id":"s","name":"system-admin"}],"clientMappings":{"realm-management":{}}}""",
        };

        var roles = await Provider(keycloak).GetRolesAsync("u-1", Ct);

        Assert.Equal(["system-admin"], roles!.Realm);
        Assert.True(roles.HasClientRoles);
    }

    [Fact]
    public async Task Disabling_an_account_keycloak_no_longer_has_succeeds_and_the_token_is_reused()
    {
        var keycloak = new FakeKeycloak { UserStatus = HttpStatusCode.NotFound };
        var provider = Provider(keycloak);

        await provider.SetEnabledAsync("gone", enabled: false, Ct);
        await provider.SetEnabledAsync("gone", enabled: false, Ct);

        Assert.Equal(1, keycloak.TokenRequests);
        Assert.DoesNotContain("POST /admin/realms/medaigency/users/gone/logout", keycloak.Order);
    }

    private static KeycloakIdentityProvider Provider(FakeKeycloak keycloak) =>
        new(new HttpClient(keycloak) { BaseAddress = new Uri("http://keycloak:8080/") },
            Options.Create(new KeycloakAdminOptions { ClientSecret = "secret" }), new KeycloakTokenCache(TimeProvider.System));

    private sealed class FakeKeycloak : HttpMessageHandler
    {
        public HttpStatusCode CreateStatus { get; init; } = HttpStatusCode.Created;

        public HttpStatusCode RoleStatus { get; init; } = HttpStatusCode.OK;

        public HttpStatusCode UserStatus { get; init; } = HttpStatusCode.NoContent;

        public string Credentials { get; init; } = "[]";

        public string Mappings { get; init; } = """{"realmMappings":[]}""";

        public int TokenRequests { get; private set; }

        public List<string> Order { get; } = [];

        public Dictionary<string, string> Bodies { get; } = [];

        public List<string?> AdminCalls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/protocol/openid-connect/token", StringComparison.Ordinal))
            {
                Assert.Null(request.Headers.Authorization);
                TokenRequests++;
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = Json("""{"access_token":"admin-token","expires_in":300}""") };
            }

            AdminCalls.Add(request.Headers.Authorization?.ToString());
            Bodies[$"{request.Method} {path}"] = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            Order.Add($"{request.Method} {path}");
            return (request.Method.Method, path) switch
            {
                ("GET", var p) when p.EndsWith("/credentials", StringComparison.Ordinal) => new HttpResponseMessage(HttpStatusCode.OK) { Content = Json(Credentials) },
                ("GET", var p) when p.EndsWith("/role-mappings", StringComparison.Ordinal) => new HttpResponseMessage(HttpStatusCode.OK) { Content = Json(Mappings) },
                ("PUT", "/admin/realms/medaigency/users/gone") => new HttpResponseMessage(UserStatus),
                ("POST", "/admin/realms/medaigency/users") => new HttpResponseMessage(CreateStatus)
                {
                    Headers = { Location = new Uri("http://keycloak:8080/admin/realms/medaigency/users/new-id") },
                },
                ("GET", _) => new HttpResponseMessage(RoleStatus) { Content = Json("""{"id":"r1","name":"decision-maker"}""") },
                _ => new HttpResponseMessage(HttpStatusCode.NoContent),
            };
        }

        private static StringContent Json(string body) => new(body, System.Text.Encoding.UTF8, "application/json");
    }
}
