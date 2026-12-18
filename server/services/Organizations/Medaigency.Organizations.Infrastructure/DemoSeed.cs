using System.Text.Json;
using System.Text.Json.Serialization;
using Medaigency.Organizations.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Medaigency.Organizations.Infrastructure;

/// <summary>Demo mode only: applies migrations and loads approved demo organisations from a JSON file into an empty database.</summary>
public static class DemoSeed
{
    private const string SeedActor = "system:demo-seed";
    private const string ApprovalActor = "system:demo-approval";

    public static async Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>().Database.MigrateAsync(cancellationToken);
    }

    public static async Task SeedAsync(IServiceProvider services, string seedFile, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>();
        if (await db.Organizations.AnyAsync(cancellationToken))
        {
            return;
        }

        await using var stream = File.OpenRead(seedFile);
        db.Organizations.AddRange(await LoadAsync(stream, cancellationToken));
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Reads the seed file into approved organisations, parents before children. Throws if any entry is invalid.</summary>
    internal static async Task<IReadOnlyList<Organization>> LoadAsync(Stream json, CancellationToken cancellationToken)
    {
        var seed = await JsonSerializer.DeserializeAsync<SeedFile>(json, Json, cancellationToken)
            ?? throw new InvalidOperationException("The seed file is empty.");
        var byKey = new Dictionary<string, Organization>();
        foreach (var item in seed.Organizations)
        {
            var parent = item.Parent is null ? null : byKey[item.Parent];
            var profile = new OrganizationProfile(
                item.Name, item.Type, item.Capabilities, item.Coverage, item.ContactName, item.ContactPhone, item.ContactEmail,
                item.RegistrationNumber, new GeoPoint(item.Latitude, item.Longitude), item.Offerings, item.BriefDescription,
                NameAr: item.NameAr, Hours: item.Hours, Activation: item.Activation, Languages: ["ar", "en"], FieldWork: item.FieldWork);
            var organization = Organization.Register(profile, parent, SeedActor, DateTimeOffset.UtcNow);
            if (!organization.IsSuccess || !organization.Value.Approve(parent, ApprovalActor, DateTimeOffset.UtcNow).IsSuccess)
            {
                throw new InvalidOperationException($"Seed organisation '{item.Key}' is invalid: {organization.Error?.Message}");
            }

            byKey[item.Key] = organization.Value;
        }

        return [.. byKey.Values];
    }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private sealed record SeedFile(SeedOrganization[] Organizations);

    private sealed record SeedOrganization(
        string Key, string? Parent, string Name, OrganizationType Type, double Latitude, double Longitude,
        Capability[] Capabilities, string[] Coverage, Offering[] Offerings,
        string ContactName, string ContactPhone, string ContactEmail, string? RegistrationNumber,
        string BriefDescription, string? NameAr, OperatingHours Hours, string? Activation, FieldWork? FieldWork);
}
