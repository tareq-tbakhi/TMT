using Medaigency.SharedKernel;

namespace Medaigency.SosIntake.Application;

public interface ISosIntakeService
{
    Task<Result<Guid>> SubmitAsync(string reporterSubject, SubmitSosCommand command, CancellationToken cancellationToken);
}
