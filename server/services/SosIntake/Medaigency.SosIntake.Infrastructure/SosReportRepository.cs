using Medaigency.SosIntake.Application;
using Medaigency.SosIntake.Domain;

namespace Medaigency.SosIntake.Infrastructure;

internal sealed class SosReportRepository(SosIntakeDbContext db) : ISosReportRepository
{
    public void Add(SosReport entity) => db.SosReports.Add(entity);
}
