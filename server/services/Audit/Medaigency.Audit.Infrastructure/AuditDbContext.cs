using Medaigency.Audit.Domain;
using Medaigency.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Medaigency.Audit.Infrastructure;

internal sealed class AuditDbContext(DbContextOptions<AuditDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<AuditEntry>(entry =>
        {
            entry.Property(e => e.ActorSubject).HasMaxLength(64);
            entry.Property(e => e.Action).HasMaxLength(64);
            entry.Property(e => e.Resource).HasMaxLength(256);
            entry.HasIndex(e => e.OccurredAt);
        });
}
