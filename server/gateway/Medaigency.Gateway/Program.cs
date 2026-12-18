using System.Threading.RateLimiting;
using Medaigency.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults(withOpenApi: false);

// Limit per signed-in user (many staff share one IP in an EOC room or behind mobile NAT); IP only for anonymous calls.
// Tune the numbers before the pilot.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        RateLimitPartition.GetTokenBucketLimiter(
            context.User.FindFirst("sub")?.Value is { } subject
                ? "user:" + subject
                : "ip:" + context.Connection.RemoteIpAddress,
            _ => new TokenBucketRateLimiterOptions
            {
                TokenLimit = 60,
                TokensPerPeriod = 20,
                ReplenishmentPeriod = TimeSpan.FromSeconds(1),
                QueueLimit = 0,
            }));
});
// SOS intake is the one route a signed-in citizen may use; every other route keeps the staff-only default.
builder.Services.AddAuthorizationBuilder().AddPolicy("signed-in", policy => policy.RequireAuthenticatedUser());
builder.Services.AddResponseCompression(options => options.EnableForHttps = true);
builder.Services.AddReverseProxy().LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

var app = builder.Build();
app.UseResponseCompression();
app.UseServiceDefaults(afterAuthentication: pipeline => pipeline.UseRateLimiter());
app.MapReverseProxy();
app.Run();
