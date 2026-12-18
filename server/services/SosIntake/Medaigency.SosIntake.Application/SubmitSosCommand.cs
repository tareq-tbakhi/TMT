namespace Medaigency.SosIntake.Application;

/// <summary>Latitude and longitude are nullable so a missing value is rejected instead of becoming 0,0.</summary>
public sealed record SubmitSosCommand(double? Latitude, double? Longitude, string Description);
