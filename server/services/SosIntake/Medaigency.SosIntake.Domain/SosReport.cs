using Medaigency.SharedKernel;

namespace Medaigency.SosIntake.Domain;

public sealed class SosReport(string reporterSubject, double latitude, double longitude, string description) : Entity
{
    public const int MaxDescriptionLength = 2000;

    public string ReporterSubject { get; private set; } = reporterSubject;

    public double Latitude { get; private set; } = latitude;

    public double Longitude { get; private set; } = longitude;

    public string Description { get; private set; } = description;

    public DateTimeOffset ReceivedAt { get; private set; } = DateTimeOffset.UtcNow;
}
