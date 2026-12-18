namespace Medaigency.Routing.Domain;

/// <summary>Governorate centres and distances. Nearest centre is an approximation until PostGIS polygons arrive (D2.x GIS stack).</summary>
public static class Geography
{
    private static readonly (string Code, double Latitude, double Longitude)[] Centres =
    [
        ("jenin", 32.4633, 35.3000), ("tubas", 32.3209, 35.3699), ("tulkarm", 32.3104, 35.0286), ("nablus", 32.2211, 35.2544),
        ("qalqilya", 32.1897, 34.9706), ("salfit", 32.0833, 35.1806), ("ramallah-al-bireh", 31.9038, 35.2034),
        ("jericho-al-aghwar", 31.8570, 35.4600), ("jerusalem", 31.7780, 35.2354), ("bethlehem", 31.7054, 35.2024),
        ("hebron", 31.5326, 35.0998), ("north-gaza", 31.5450, 34.5050), ("gaza", 31.5017, 34.4668),
        ("deir-al-balah", 31.4180, 34.3510), ("khan-yunis", 31.3462, 34.3060), ("rafah", 31.2870, 34.2595),
    ];

    public static string NearestGovernorate(double latitude, double longitude) =>
        Centres.MinBy(c => DistanceKm(latitude, longitude, c.Latitude, c.Longitude)).Code;

    /// <summary>Great-circle distance (haversine), in kilometres.</summary>
    public static double DistanceKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double EarthRadiusKm = 6371;
        var dLat = double.DegreesToRadians(lat2 - lat1);
        var dLon = double.DegreesToRadians(lon2 - lon1);
        var a = Math.Pow(Math.Sin(dLat / 2), 2)
            + (Math.Cos(double.DegreesToRadians(lat1)) * Math.Cos(double.DegreesToRadians(lat2)) * Math.Pow(Math.Sin(dLon / 2), 2));
        return 2 * EarthRadiusKm * Math.Asin(Math.Sqrt(a));
    }
}
