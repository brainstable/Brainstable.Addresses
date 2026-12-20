using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Brainstable.Addresses.Contracts;

namespace Brainstable.Addresses.Tests;

public sealed class RoutingApiIntegrationTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public RoutingApiIntegrationTests()
    {
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task Get_route_returns_osrm_route_with_geometry_and_steps()
    {
        _factory.Routing.Handler = (_, _) => Task.FromResult<RouteResponse?>(CreateRoute());

        var response = await _client.GetAsync(
            "/api/v1/routes?fromLatitude=55.7558&fromLongitude=37.6173" +
            "&toLatitude=55.7583389&toLongitude=37.6110096");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.Equal("osrm", root.GetProperty("provider").GetString());
        Assert.Equal("driving", root.GetProperty("profile").GetString());
        Assert.Equal(1782.1, root.GetProperty("distanceMeters").GetDouble());
        Assert.Equal(320.7, root.GetProperty("durationSeconds").GetDouble());
        Assert.Equal(55.7558, root.GetProperty("from").GetProperty("latitude").GetDouble());
        Assert.Equal(37.6173, root.GetProperty("from").GetProperty("longitude").GetDouble());
        Assert.Equal(55.7583389, root.GetProperty("to").GetProperty("latitude").GetDouble());
        Assert.Equal(55.7583389, root.GetProperty("snappedTo").GetProperty("latitude").GetDouble());
        var geometry = root.GetProperty("geometry");
        Assert.Equal(2, geometry.GetArrayLength());
        Assert.Equal(37.6173, geometry[0].GetProperty("longitude").GetDouble());
        Assert.Equal(55.7558, geometry[0].GetProperty("latitude").GetDouble());

        var steps = root.GetProperty("steps");
        Assert.Equal(1, steps.GetArrayLength());
        Assert.Equal("Тверская улица", steps[0].GetProperty("roadName").GetString());
        Assert.Equal("depart", steps[0].GetProperty("maneuverType").GetString());
        Assert.Equal("left", steps[0].GetProperty("maneuverModifier").GetString());

        var request = Assert.Single(_factory.Routing.Requests);
        Assert.Equal("driving", request.Profile);
        Assert.Equal(55.7558, request.From.Latitude);
        Assert.Equal(37.6110096, request.To.Longitude);
    }

    [Fact]
    public async Task Post_route_accepts_two_points_in_json_body()
    {
        _factory.Routing.Handler = (_, _) => Task.FromResult<RouteResponse?>(CreateRoute());

        var response = await _client.PostAsJsonAsync(
            "/api/v1/routes",
            new
            {
                from = new { latitude = 55.7558, longitude = 37.6173 },
                to = new { latitude = 55.7583389, longitude = 37.6110096 },
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("osrm", document.RootElement.GetProperty("provider").GetString());
        var request = Assert.Single(_factory.Routing.Requests);
        Assert.Equal(37.6173, request.From.Longitude);
        Assert.Equal(55.7583389, request.To.Latitude);
    }

    [Fact]
    public async Task Route_validates_missing_and_out_of_range_coordinates()
    {
        var missing = await _client.GetAsync("/api/v1/routes");

        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal("application/problem+json", missing.Content.Headers.ContentType?.MediaType);
        using (var document = JsonDocument.Parse(await missing.Content.ReadAsStringAsync()))
        {
            var root = document.RootElement;
            Assert.Equal("VALIDATION_ERROR", root.GetProperty("code").GetString());
            Assert.Contains(
                "широту начальной точки",
                root.GetProperty("errors").GetProperty("fromLatitude")[0].GetString());
            Assert.Contains(
                "долготу конечной точки",
                root.GetProperty("errors").GetProperty("toLongitude")[0].GetString());
        }

        var range = await _client.GetAsync(
            "/api/v1/routes?fromLatitude=91&fromLongitude=37.6173" +
            "&toLatitude=55.7583389&toLongitude=181");

        Assert.Equal(HttpStatusCode.BadRequest, range.StatusCode);
        using (var document = JsonDocument.Parse(await range.Content.ReadAsStringAsync()))
        {
            var root = document.RootElement;
            Assert.Equal("VALIDATION_ERROR", root.GetProperty("code").GetString());
            Assert.Contains(
                "от -90 до 90",
                root.GetProperty("errors").GetProperty("fromLatitude")[0].GetString());
            Assert.Contains(
                "от -180 до 180",
                root.GetProperty("errors").GetProperty("toLongitude")[0].GetString());
        }

        var postMissing = await _client.PostAsJsonAsync("/api/v1/routes", new { });
        Assert.Equal(HttpStatusCode.BadRequest, postMissing.StatusCode);

        var postRange = await _client.PostAsJsonAsync(
            "/api/v1/routes",
            new
            {
                from = new { latitude = 55.7558, longitude = 181 },
                to = new { latitude = 55.7583389, longitude = 37.6110096 },
            });
        Assert.Equal(HttpStatusCode.BadRequest, postRange.StatusCode);
        using (var document = JsonDocument.Parse(await postRange.Content.ReadAsStringAsync()))
        {
            var root = document.RootElement;
            Assert.Equal("VALIDATION_ERROR", root.GetProperty("code").GetString());
            Assert.Contains(
                "от −180 до 180",
                root.GetProperty("errors").GetProperty("from.longitude")[0].GetString());
        }

        Assert.Empty(_factory.Routing.Requests);
    }

    [Fact]
    public async Task Route_returns_404_when_osrm_has_no_route()
    {
        _factory.Routing.Handler = (_, _) => Task.FromResult<RouteResponse?>(null);

        var response = await _client.GetAsync(
            "/api/v1/routes?fromLatitude=55.7558&fromLongitude=37.6173" +
            "&toLatitude=55.7583389&toLongitude=37.6110096");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("ROUTING_NOT_FOUND", document.RootElement.GetProperty("code").GetString());
        Assert.Equal(404, document.RootElement.GetProperty("status").GetInt32());
    }

    public void Dispose() => _factory.Dispose();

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
