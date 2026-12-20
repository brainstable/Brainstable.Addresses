using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Errors;
using Brainstable.Addresses.Routing;
using Microsoft.Extensions.Options;

namespace Brainstable.Addresses.Tests;

public sealed class RoutingServiceTests
{
    private readonly StubRoutingProvider _provider = new();

    [Fact]
    public async Task BuildRoute_passes_profile_and_returns_provider_route()
    {
        var expected = CreateRoute();
        _provider.Handler = (_, _) => Task.FromResult<RouteResponse?>(expected);
        var service = CreateService();

        var result = await service.BuildRouteAsync(
            expected.From,
            expected.To,
            CancellationToken.None);

        Assert.Same(expected, result);
        var request = Assert.Single(_provider.Requests);
        Assert.Equal("driving", request.Profile);
        Assert.Equal(expected.From, request.From);
        Assert.Equal(expected.To, request.To);
    }

    [Fact]
    public async Task BuildRoute_throws_404_when_provider_returns_null()
    {
        _provider.Handler = (_, _) => Task.FromResult<RouteResponse?>(null);
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            service.BuildRouteAsync(
                new Coordinates { Latitude = 55.7558, Longitude = 37.6173 },
                new Coordinates { Latitude = 55.7583389, Longitude = 37.6110096 },
                CancellationToken.None));

        Assert.Equal(404, exception.StatusCode);
        Assert.Equal("ROUTING_NOT_FOUND", exception.Code);
        Assert.Single(_provider.Requests);
    }

    [Theory]
    [InlineData(91, 37.6173, 55.7583389, 37.6110096)]
    [InlineData(55.7558, 37.6173, -91, 37.6110096)]
    [InlineData(55.7558, 181, 55.7583389, 37.6110096)]
    [InlineData(55.7558, 37.6173, 55.7583389, -181)]
    [InlineData(double.NaN, 37.6173, 55.7583389, 37.6110096)]
    public async Task BuildRoute_throws_400_for_invalid_coordinates(
        double fromLatitude,
        double fromLongitude,
        double toLatitude,
        double toLongitude)
    {
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            service.BuildRouteAsync(
                new Coordinates { Latitude = fromLatitude, Longitude = fromLongitude },
                new Coordinates { Latitude = toLatitude, Longitude = toLongitude },
                CancellationToken.None));

        Assert.Equal(400, exception.StatusCode);
        Assert.Equal("INVALID_ROUTE_COORDINATES", exception.Code);
        Assert.Empty(_provider.Requests);
    }

    private RoutingService CreateService() =>
        new(_provider, Options.Create(new RoutingOptions { Profile = "driving" }));

    private static RouteResponse CreateRoute() => new()
    {
        Profile = "driving",
        Provider = "osrm",
        From = new Coordinates { Latitude = 55.7558, Longitude = 37.6173 },
        To = new Coordinates { Latitude = 55.7583389, Longitude = 37.6110096 },
        SnappedFrom = new Coordinates { Latitude = 55.7558, Longitude = 37.6173 },
        SnappedTo = new Coordinates { Latitude = 55.7583389, Longitude = 37.6110096 },
        DistanceMeters = 1782.1,
        DurationSeconds = 320.7,
        Geometry =
        [
            new Coordinates { Latitude = 55.7558, Longitude = 37.6173 },
            new Coordinates { Latitude = 55.7583389, Longitude = 37.6110096 },
        ],
        Steps =
        [
            new RouteStep
            {
                RoadName = "Тверская улица",
                DistanceMeters = 1782.1,
                DurationSeconds = 320.7,
                ManeuverType = "depart",
                ManeuverModifier = "left",
            },
        ],
    };
}
