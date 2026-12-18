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
        });
    }
}
