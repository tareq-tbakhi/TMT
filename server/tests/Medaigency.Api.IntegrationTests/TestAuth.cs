using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Medaigency.Api.IntegrationTests;

/// <summary>Signs the caller in from test headers, so the real role policies run without Keycloak.</summary>
internal sealed class TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Test";
    public const string RolesHeader = "X-Test-Roles";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(RolesHeader, out var roles))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        Claim[] claims = [new("sub", "test-user-" + roles), .. roles.ToString().Split(',').Select(role => new Claim(ClaimTypes.Role, role))];
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }
}

/// <summary>Hosts one service in memory with test sign-in and test doubles for its outer ports.</summary>
internal sealed class ServiceHost<TEntry>(Action<IServiceCollection> replace) : WebApplicationFactory<TEntry>
    where TEntry : class
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Keycloak:Authority", "http://keycloak.test/realms/medaigency");
        builder.UseSetting("Keycloak:Audience", "medaigency-api");
        builder.UseSetting("ConnectionStrings:Organizations", "Host=unused;Database=unused");
        builder.UseSetting("ConnectionStrings:Incidents", "Host=unused;Database=unused");
        builder.UseSetting("Services:Routing:Grpc", "http://localhost:1");
        builder.UseSetting("ConnectionStrings:Identity", "Host=unused;Database=unused");
        builder.UseSetting("Services:Organizations:Grpc", "http://localhost:1");
        builder.UseSetting("KeycloakAdmin:BaseUrl", "http://localhost:1");
        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
            }).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });

            // No account expiry runs against the unused database.
            foreach (var job in services.Where(d => d.ImplementationType?.Name == "AccountExpiryJob").ToList())
            {
                services.Remove(job);
            }
            replace(services);
        });
    }

    public HttpClient As(string? roles)
    {
        var client = CreateClient();
        if (roles is not null)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.RolesHeader, roles);
        }

        return client;
    }
}
