namespace ReliefHub.Application.Common;

/// <summary>Great-circle Haversine distance utility for Sri Lanka geographic coordinates.</summary>
public static class GeoDistance
{
    private const double EarthRadiusKm = 6371.0;

    /// <summary>Calculates straight-line distance in kilometers between two WGS84 coordinates.</summary>
    public static decimal CalculateKm(decimal lat1, decimal lng1, decimal lat2, decimal lng2)
    {
        var dLat = DegreesToRadians((double)(lat2 - lat1));
        var dLng = DegreesToRadians((double)(lng2 - lng1));

        var a = Math.Pow(Math.Sin(dLat / 2.0), 2) +
                Math.Cos(DegreesToRadians((double)lat1)) *
                Math.Cos(DegreesToRadians((double)lat2)) *
                Math.Pow(Math.Sin(dLng / 2.0), 2);

        var c = 2.0 * Math.Asin(Math.Min(1.0, Math.Sqrt(a)));
        return Math.Round((decimal)(EarthRadiusKm * c), 2);
    }

    private static double DegreesToRadians(double deg) => deg * (Math.PI / 180.0);
}
