using PatiIz.Domain.Common;

namespace PatiIz.UnitTests.Domain;

public sealed class GeoLocationTests
{
    [Fact]
    public void Create_puts_longitude_in_X_and_latitude_in_Y_with_wgs84_srid()
    {
        // Kadıköy, İstanbul: enlem ~40.99 K, boylam ~29.03 D.
        var point = GeoLocation.Create(latitude: 40.98765, longitude: 29.02543);

        Assert.Equal(29.02543, point.X);
        Assert.Equal(40.98765, point.Y);
        Assert.Equal(4326, point.SRID);
        Assert.Equal(40.98765, point.Latitude());
        Assert.Equal(29.02543, point.Longitude());
    }

    [Theory]
    [InlineData(91, 29)]
    [InlineData(-91, 29)]
    [InlineData(41, 181)]
    [InlineData(41, -181)]
    [InlineData(double.NaN, 29)]
    public void Create_rejects_out_of_range_coordinates(double lat, double lon) =>
        Assert.Throws<DomainRuleException>(() => GeoLocation.Create(lat, lon));

    [Fact]
    public void Approximate_rounds_to_coarse_grid_and_keeps_order()
    {
        var (lat, lon) = GeoLocation.Approximate(GeoLocation.Create(40.98765, 29.02543));
        Assert.Equal(40.99, lat);
        Assert.Equal(29.03, lon);
    }
}
