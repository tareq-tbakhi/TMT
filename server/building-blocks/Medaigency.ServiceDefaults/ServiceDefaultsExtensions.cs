using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using Serilog.Events;

namespace Medaigency.ServiceDefaults;

/// <summary>Shared hosting setup for every service: logging, errors, health, OpenAPI, security headers and deny-by-default auth.</summary>
public static class ServiceDefaultsExtensions
{
    /// <param name="builder">The application builder.</param>
    /// <param name="withOpenApi">False for hosts without endpoints of their own, such as the gateway.</param>
    public static WebApplicationBuilder AddServiceDefaults(this WebApplicationBuilder builder, bool withOpenApi = true)
    {
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.AddServerHeader = false);
        builder.Services.AddSerilog((_, logger) => logger.ReadFrom.Configuration(builder.Configuration));
        builder.Services.AddProblemDetails();
        builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        builder.Services.AddHealthChecks();
        if (withOpenApi)
        {
            builder.Services.AddOpenApi();
            builder.Services.AddSingleton<OpenApiEnabled>();
        }

        AddKeycloakAuthentication(builder);
        return builder;
    }

    /// <param name="app">The application.</param>
    /// <param name="afterAuthentication">Optional middleware that needs the signed-in user, such as a per-user rate limiter.</param>
    public static WebApplication UseServiceDefaults(this WebApplication app, Action<IApplicationBuilder>? afterAuthentication = null)
    {
        app.UseExceptionHandler();
        app.UseSerilogRequestLogging(options => options.GetLevel = RequestLogLevel);
        app.Use((context, next) =>
        {
            var headers = context.Response.Headers;
            headers.CacheControl = "no-store";
            headers.XContentTypeOptions = "nosniff";
            headers["Referrer-Policy"] = "no-referrer";
            return next(context);
        });
        app.UseAuthentication();
        afterAuthentication?.Invoke(app);
        app.UseAuthorization();
        app.MapHealthChecks("/health").AllowAnonymous();
        if (app.Environment.IsDevelopment() && app.Services.GetService<OpenApiEnabled>() is not null)
        {
            app.MapOpenApi().AllowAnonymous();
        }

        return app;
    }

    private static LogEventLevel RequestLogLevel(HttpContext context, double elapsedMilliseconds, Exception? exception) =>
        exception is not null || context.Response.StatusCode >= StatusCodes.Status500InternalServerError ? LogEventLevel.Error
        : context.Request.Path.StartsWithSegments("/health") ? LogEventLevel.Verbose
        : LogEventLevel.Information;

    private static void AddKeycloakAuthentication(WebApplicationBuilder builder)
    {
        var configured = builder.Configuration.GetSection(KeycloakOptions.SectionName).Get<KeycloakOptions>();
        if (configured is null || string.IsNullOrWhiteSpace(configured.Authority) || string.IsNullOrWhiteSpace(configured.Audience))
        {
            throw new InvalidOperationException("Keycloak:Authority and Keycloak:Audience must be configured.");
        }

        KeycloakOptions keycloak = configured;
        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = keycloak.Authority;
                options.Audience = keycloak.Audience;
                if (!string.IsNullOrWhiteSpace(keycloak.MetadataAddress))
                {
                    // Keys come from the internal address; the issuer stays the public realm URL.
                    options.MetadataAddress = keycloak.MetadataAddress;
                    options.TokenValidationParameters.ValidIssuer = keycloak.Authority;
                }

                options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
                options.MapInboundClaims = false;
                options.IncludeErrorDetails = false;
                options.TokenValidationParameters.NameClaimType = "preferred_username";
                options.TokenValidationParameters.ValidAlgorithms = [SecurityAlgorithms.RsaSha256];
                options.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30);
                options.Events = new JwtBearerEvents
                {
                    // Keycloak access tokens only: never an ID or refresh token that happens to carry the audience.
                    OnTokenValidated = context =>
                    {
                        if (context.Principal?.FindFirst("typ")?.Value != "Bearer")
                        {
                            context.Fail("Only access tokens are accepted.");
                        }

                        return Task.CompletedTask;
                    },
                };
            });

        builder.Services.AddSingleton<IClaimsTransformation, KeycloakRolesTransformation>();

        // Deny by default: staff roles only. Endpoints for citizens opt in explicitly.
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireRole(MedaigencyRoles.Staff).Build());
    }

    private sealed class OpenApiEnabled;
}
