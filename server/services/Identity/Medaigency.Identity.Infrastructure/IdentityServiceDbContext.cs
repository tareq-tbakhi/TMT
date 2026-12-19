using Medaigency.Identity.Domain;
using Medaigency.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Medaigency.Identity.Infrastructure;

internal sealed class IdentityServiceDbContext(DbContextOptions<IdentityServiceDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();

    public DbSet<FieldTeam> FieldTeams => Set<FieldTeam>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserProfile>(profile =>
        {
            profile.Property(p => p.Subject).HasMaxLength(64);
            profile.HasIndex(p => p.Subject).IsUnique();
            profile.Property(p => p.Email).HasMaxLength(UserProfile.MaxEmailLength);
            profile.HasIndex(p => p.Email).IsUnique();
            profile.Property(p => p.FirstName).HasMaxLength(UserProfile.MaxNameLength);
            profile.Property(p => p.LastName).HasMaxLength(UserProfile.MaxNameLength);
            profile.Property(p => p.Role).HasMaxLength(64);
            profile.Property(p => p.CreatedBy).HasMaxLength(64);
            profile.Property(p => p.ChangedBy).HasMaxLength(64);
            profile.HasIndex(p => p.OrganizationId);
            profile.Property(p => p.Phone).HasMaxLength(UserProfile.MaxPhoneLength);
            profile.HasOne<FieldTeam>().WithMany().HasForeignKey(p => p.TeamId).OnDelete(DeleteBehavior.Restrict);

            // The expiry job looks only at enabled, end-dated accounts.
            profile.HasIndex(p => p.AccessUntil).HasFilter("\"AccessUntil\" IS NOT NULL AND NOT \"IsDisabled\"");
        });

        modelBuilder.Entity<FieldTeam>(team =>
        {
            team.Property(t => t.Name).HasMaxLength(FieldTeam.MaxNameLength);
            team.Property(t => t.Type).HasMaxLength(64);
            team.Property(t => t.Area).HasMaxLength(64);
            team.Property(t => t.Status).HasConversion<string>().HasMaxLength(16);
            team.Property(t => t.ChangedBy).HasMaxLength(64);
            team.HasIndex(t => t.OrganizationId);
        });
    }
}
