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

    private static KeycloakIdentityProvider Provider(FakeKeycloak keycloak) =>
        new(new HttpClient(keycloak) { BaseAddress = new Uri("http://keycloak:8080/") },
            Options.Create(new KeycloakAdminOptions { ClientSecret = "secret" }));

    private sealed class FakeKeycloak : HttpMessageHandler
    {
        public HttpStatusCode CreateStatus { get; init; } = HttpStatusCode.Created;

        public HttpStatusCode RoleStatus { get; init; } = HttpStatusCode.OK;

        public Dictionary<string, string> Bodies { get; } = [];

        public List<string?> AdminCalls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/protocol/openid-connect/token", StringComparison.Ordinal))
            {
                Assert.Null(request.Headers.Authorization);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"access_token":"admin-token"}""", System.Text.Encoding.UTF8, "application/json") };
            }

            AdminCalls.Add(request.Headers.Authorization?.ToString());
            Bodies[$"{request.Method} {path}"] = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            return (request.Method.Method, path) switch
            {
                ("POST", "/admin/realms/medaigency/users") => new HttpResponseMessage(CreateStatus)
                {
                    Headers = { Location = new Uri("http://keycloak:8080/admin/realms/medaigency/users/new-id") },
                },
                ("GET", _) => new HttpResponseMessage(RoleStatus) { Content = new StringContent("""{"id":"r1","name":"decision-maker"}""", System.Text.Encoding.UTF8, "application/json") },
                _ => new HttpResponseMessage(HttpStatusCode.NoContent),
            };
        }
    }
}
