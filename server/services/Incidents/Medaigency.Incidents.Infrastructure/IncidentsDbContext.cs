using Medaigency.Incidents.Domain;
using Medaigency.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Medaigency.Incidents.Infrastructure;

internal sealed class IncidentsDbContext(DbContextOptions<IncidentsDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<Incident> Incidents => Set<Incident>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasSequence<long>("incident_numbers");
        modelBuilder.Entity<Incident>(incident =>
        {
            incident.Property(i => i.Number).HasDefaultValueSql("nextval('incident_numbers')").ValueGeneratedOnAdd();
            incident.HasIndex(i => i.Number).IsUnique();
            incident.Property(i => i.Title).HasMaxLength(Incident.MaxTitleLength);
            incident.Property(i => i.Description).HasMaxLength(Incident.MaxDescriptionLength);
            incident.Property(i => i.Governorate).HasMaxLength(32);
            incident.Property(i => i.IncidentType).HasMaxLength(64);
            incident.Property(i => i.Model).HasMaxLength(64);
            incident.Property(i => i.Severity).HasConversion<string>().HasMaxLength(16);
            incident.Property(i => i.Status).HasConversion<string>().HasMaxLength(16);
            incident.Property(i => i.RoutingJson).HasColumnType("jsonb");
            incident.Property(i => i.ReportedBy).HasMaxLength(64);
            incident.Property(i => i.DecidedBy).HasMaxLength(64);
            incident.Property(i => i.StatusReason).HasMaxLength(Incident.MaxReasonLength);
            incident.HasIndex(i => new { i.Status, i.ReportedAt });
            incident.HasIndex(i => i.ReportedAt).IsDescending(); // the map and board: newest first, any status
            incident.OwnsMany(i => i.Assignments, assignment =>
            {
                assignment.ToTable("IncidentAssignments");
                assignment.WithOwner().HasForeignKey("IncidentId");
                assignment.HasKey(a => a.Id);
                assignment.Property(a => a.Id).ValueGeneratedNever();
                assignment.Property(a => a.OrganizationName).HasMaxLength(200);
                assignment.Property(a => a.Capability).HasMaxLength(32);
                assignment.Property(a => a.Status).HasConversion<string>().HasMaxLength(16);
                assignment.Property(a => a.RequestedBy).HasMaxLength(64);
                assignment.HasIndex(a => a.OrganizationId);
            });
            incident.Navigation(i => i.Assignments).UsePropertyAccessMode(PropertyAccessMode.Field);
        });
    }
}
