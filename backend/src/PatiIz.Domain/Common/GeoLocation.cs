using NetTopologySuite;
using NetTopologySuite.Geometries;

namespace PatiIz.Domain.Common;

/// <summary>
/// WGS84 (SRID 4326) noktaları için tek giriş noktası.
/// NetTopologySuite sırası: X = boylam (longitude), Y = enlem (latitude).
/// </summary>
public static class GeoLocation
{
    public const int Srid = 4326;

    private static readonly GeometryFactory Factory =
        NtsGeometryServices.Instance.CreateGeometryFactory(srid: Srid);

    public static Point Create(double latitude, double longitude)
    {
        if (double.IsNaN(latitude) || latitude is < -90 or > 90)
            throw new DomainRuleException("location.latitude", "Enlem -90 ile 90 arasında olmalı.");
        if (double.IsNaN(longitude) || longitude is < -180 or > 180)
            throw new DomainRuleException("location.longitude", "Boylam -180 ile 180 arasında olmalı.");

        return Factory.CreatePoint(new Coordinate(x: longitude, y: latitude));
    }

    public static double Latitude(this Point point) => point.Y;
    public static double Longitude(this Point point) => point.X;

    /// <summary>
    /// Herkese açık gösterim için konumu kaba bir ızgaraya yuvarlar (2 ondalık ≈ 1,1 km enlem).
    /// Tam konum yalnızca vaka sahibine gösterilir.
    /// </summary>
    public static (double Latitude, double Longitude) Approximate(Point point, int decimals = 2) =>
        (Math.Round(point.Y, decimals, MidpointRounding.AwayFromZero),
         Math.Round(point.X, decimals, MidpointRounding.AwayFromZero));
}
