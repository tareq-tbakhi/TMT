using Medaigency.Identity.Domain;
using Medaigency.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Medaigency.Identity.Infrastructure;

internal sealed class IdentityServiceDbContext(DbContextOptions<IdentityServiceDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();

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
        });
    }
}
