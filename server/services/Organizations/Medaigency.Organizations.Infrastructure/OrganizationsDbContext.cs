using System.Text.Json;
using System.Text.Json.Serialization;
using Medaigency.Organizations.Domain;
using Medaigency.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Medaigency.Organizations.Infrastructure;

internal sealed class OrganizationsDbContext(DbContextOptions<OrganizationsDbContext> options) : DbContext(options), IUnitOfWork
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public DbSet<Organization> Organizations => Set<Organization>();

    public DbSet<Lookup> Lookups => Set<Lookup>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Organization>(organization =>
        {
            organization.Property(o => o.Name).HasMaxLength(Organization.MaxNameLength);
            organization.Property(o => o.NameAr).HasMaxLength(Organization.MaxNameLength);
            organization.Property(o => o.BriefDescription).HasMaxLength(Organization.MaxBriefLength);
            organization.Property(o => o.BriefDescriptionAr).HasMaxLength(Organization.MaxBriefLength);
            organization.Property(o => o.Description).HasMaxLength(Organization.MaxDescriptionLength);
            organization.Property(o => o.Type).HasConversion<string>().HasMaxLength(32);
            organization.Property(o => o.Status).HasConversion<string>().HasMaxLength(16);
            organization.Property(o => o.Hours).HasConversion<string>().HasMaxLength(16);
            organization.Property(o => o.Sensitivity).HasConversion<string>().HasMaxLength(16);
            organization.PrimitiveCollection(o => o.Capabilities).ElementType().HasConversion<string>();
            organization.Property(o => o.Activation).HasMaxLength(Organization.MaxShortTextLength);
            organization.Property(o => o.ContactName).HasMaxLength(Organization.MaxNameLength);
            organization.Property(o => o.ContactPhone).HasMaxLength(Organization.MaxPhoneLength);
            organization.Property(o => o.ContactEmail).HasMaxLength(Organization.MaxEmailLength);
            organization.Property(o => o.RegistrationNumber).HasMaxLength(Organization.MaxRegistrationNumberLength);
            organization.Property(o => o.RegisteredBy).HasMaxLength(64);
            organization.Property(o => o.DecidedBy).HasMaxLength(64);
            organization.Property(o => o.ChangedBy).HasMaxLength(64);
            organization.Property(o => o.StatusReason).HasMaxLength(Organization.MaxReasonLength);
            Jsonb(organization.Property(o => o.Offerings), []);
            Jsonb(organization.Property(o => o.Sites), []);
            Jsonb(organization.Property(o => o.AdminContact), null);
            Jsonb(organization.Property(o => o.EscalationContact), null);
            Jsonb(organization.Property(o => o.PendingChange), null);
            organization.Property(o => o.ChangeRejectionReason).HasMaxLength(Organization.MaxReasonLength);
            organization.HasIndex(o => o.Status);
        });

        modelBuilder.Entity<Lookup>(lookup =>
        {
            lookup.Property(l => l.Kind).HasConversion<string>().HasMaxLength(16);
            lookup.Property(l => l.Code).HasMaxLength(Lookup.MaxCodeLength);
            lookup.Property(l => l.NameEn).HasMaxLength(Lookup.MaxNameLength);
            lookup.Property(l => l.NameAr).HasMaxLength(Lookup.MaxNameLength);
            lookup.Property(l => l.Category).HasConversion<string>().HasMaxLength(32);
            lookup.HasIndex(l => new { l.Kind, l.Code }).IsUnique();
            lookup.HasData(LookupSeed.Rows());
        });
    }

    /// <summary>Stores a value object as jsonb; change tracking compares the JSON.</summary>
    private static void Jsonb<T>(PropertyBuilder<T> property, T empty) =>
        property.HasColumnType("jsonb").HasConversion(
            value => JsonSerializer.Serialize(value, Json),
            json => JsonSerializer.Deserialize<T>(json, Json) ?? empty,
            new ValueComparer<T>(
                (a, b) => JsonSerializer.Serialize(a, Json) == JsonSerializer.Serialize(b, Json),
                value => JsonSerializer.Serialize(value, Json).GetHashCode(StringComparison.Ordinal),
                value => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, Json), Json)!));
}
