using Medaigency.SharedKernel;
using Medaigency.SosIntake.Domain;

namespace Medaigency.SosIntake.Application;

internal sealed class SosIntakeService(ISosReportRepository reports, IUnitOfWork unitOfWork) : ISosIntakeService
{
    public async Task<Result<Guid>> SubmitAsync(string reporterSubject, SubmitSosCommand command, CancellationToken cancellationToken)
    {
        if (command.Latitude is not { } latitude || command.Longitude is not { } longitude || !IsWithin(latitude, 90) || !IsWithin(longitude, 180))
        {
            return Result<Guid>.Failure(Error.Validation("A valid location is required."));
        }

        if (string.IsNullOrWhiteSpace(command.Description) || command.Description.Length > SosReport.MaxDescriptionLength)
        {
            return Result<Guid>.Failure(Error.Validation($"A description of up to {SosReport.MaxDescriptionLength} characters is required."));
        }

        var report = new SosReport(reporterSubject, latitude, longitude, command.Description.Trim());
        reports.Add(report);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<Guid>.Success(report.Id);
    }

    private static bool IsWithin(double value, double limit) => double.IsFinite(value) && Math.Abs(value) <= limit;
}
