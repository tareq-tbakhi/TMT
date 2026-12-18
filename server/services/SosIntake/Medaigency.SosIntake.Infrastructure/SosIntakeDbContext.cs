using Medaigency.SharedKernel;
using Medaigency.SosIntake.Domain;
using Microsoft.EntityFrameworkCore;

namespace Medaigency.SosIntake.Infrastructure;

internal sealed class SosIntakeDbContext(DbContextOptions<SosIntakeDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<SosReport> SosReports => Set<SosReport>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<SosReport>(report =>
        {
            report.Property(r => r.ReporterSubject).HasMaxLength(64);
            report.Property(r => r.Description).HasMaxLength(SosReport.MaxDescriptionLength);
        });
}
