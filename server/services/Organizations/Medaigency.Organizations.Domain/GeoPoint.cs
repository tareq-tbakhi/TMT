namespace Medaigency.Organizations.Domain;

/// <summary>A WGS 84 point inside the service area: the West Bank, including East Jerusalem, and the Gaza Strip (D1.1 §9.1).</summary>
public readonly record struct GeoPoint(double Latitude, double Longitude)
{
    public bool IsInsideServiceExtent => Latitude is >= 31.2 and <= 32.6 && Longitude is >= 34.2 and <= 35.6;
}
