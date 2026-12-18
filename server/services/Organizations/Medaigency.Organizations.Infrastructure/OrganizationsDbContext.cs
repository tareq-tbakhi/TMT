using System.Text.Json;
using System.Text.Json.Serialization;
using Medaigency.Organizations.Domain;
using Medaigency.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Medaigency.Organizations.Infrastructure;

internal sealed class OrganizationsDbContext(DbContextOptions<OrganizationsDbContext> options) : DbContext(options), IUnitOfWork
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public DbSet<Organization> Organizations => Set<Organization>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<Organization>(organization =>
        {
            organization.Property(o => o.Name).HasMaxLength(Organization.MaxNameLength);
            organization.Property(o => o.Type).HasConversion<string>().HasMaxLength(32);
            organization.Property(o => o.Status).HasConversion<string>().HasMaxLength(16);
            organization.PrimitiveCollection(o => o.Capabilities).ElementType().HasConversion<string>();
            organization.Property(o => o.ContactName).HasMaxLength(Organization.MaxNameLength);
            organization.Property(o => o.ContactPhone).HasMaxLength(Organization.MaxPhoneLength);
            organization.Property(o => o.ContactEmail).HasMaxLength(Organization.MaxEmailLength);
            organization.Property(o => o.RegistrationNumber).HasMaxLength(Organization.MaxRegistrationNumberLength);
            organization.Property(o => o.RegisteredBy).HasMaxLength(64);
            organization.Property(o => o.DecidedBy).HasMaxLength(64);
            organization.Property(o => o.StatusReason).HasMaxLength(Organization.MaxReasonLength);
            organization.Property(o => o.Offerings)
                .HasColumnType("jsonb")
                .HasConversion(
                    offerings => JsonSerializer.Serialize(offerings, Json),
                    json => JsonSerializer.Deserialize<Offering[]>(json, Json) ?? Array.Empty<Offering>(),
                    new ValueComparer<Offering[]>((a, b) => a!.SequenceEqual(b!), o => o.Aggregate(0, (hash, item) => HashCode.Combine(hash, item)), o => o.ToArray()));
            organization.HasIndex(o => o.Status);
        });
}
