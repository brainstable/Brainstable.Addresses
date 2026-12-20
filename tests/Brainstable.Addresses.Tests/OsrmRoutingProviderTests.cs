using System.Net;
using System.Net.Http.Headers;
using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Errors;
using Brainstable.Addresses.Routing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Brainstable.Addresses.Tests;

public sealed class OsrmRoutingProviderTests
{
    [Fact]
    public async Task Route_builds_osrm_request_and_maps_geometry_steps_and_waypoints()
    {
        const string payload = """
            {
              "code": "Ok",
              "routes": [
                {
                  "distance": 1782.1,
                  "duration": 320.7,
                  "geometry": {
                    "type": "LineString",
                    "coordinates": [[37.6173, 55.7558], [37.614, 55.757], [37.6110096, 55.7583389]]
                  },
                  "legs": [
                    {
                      "steps": [
                        {
                          "name": "улица Тверская",
                          "distance": 100.0,
                          "duration": 20.0,
                          "maneuver": {"type": "turn", "modifier": "left"}
                        },
                        {
                          "name": "",
                          "distance": 1682.1,
                          "duration": 300.7,
                          "maneuver": {"type": "arrive", "modifier": "right"}
                        }
                      ]
                    }
                  ]
                }
              ],
              "waypoints": [
                {"location": [37.6173, 55.7558]},
                {"location": [37.6110096, 55.7583389]}
              ]
            }
            """;
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.JsonResponse(payload));
        var provider = CreateProvider(handler);

        var result = await provider.RouteAsync(CreateQuery(), CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("osrm", result.Provider);
        Assert.Equal("driving", result.Profile);
        Assert.Equal(55.7558, result.From.Latitude);
        Assert.Equal(37.6173, result.From.Longitude);
        Assert.Equal(55.7583389, result.To.Latitude);
        Assert.Equal(37.6110096, result.To.Longitude);
        Assert.Equal(55.7558, result.SnappedFrom.Latitude);
        Assert.Equal(37.6173, result.SnappedFrom.Longitude);
        Assert.Equal(55.7583389, result.SnappedTo.Latitude);
        Assert.Equal(1782.1, result.DistanceMeters);
        Assert.Equal(320.7, result.DurationSeconds);
        Assert.Equal(3, result.Geometry.Count);
        Assert.Equal(55.7558, result.Geometry[0].Latitude);
        Assert.Equal(37.6173, result.Geometry[0].Longitude);
        Assert.Equal(55.757, result.Geometry[1].Latitude);
        Assert.Equal(37.614, result.Geometry[1].Longitude);

        Assert.Equal(2, result.Steps.Count);
        Assert.Equal("улица Тверская", result.Steps[0].RoadName);
        Assert.Equal("turn", result.Steps[0].ManeuverType);
        Assert.Equal("left", result.Steps[0].ManeuverModifier);
        Assert.Equal(100, result.Steps[0].DistanceMeters);
        Assert.Equal(20, result.Steps[0].DurationSeconds);
        Assert.Null(result.Steps[1].RoadName);
        Assert.Equal("arrive", result.Steps[1].ManeuverType);

        var uri = Assert.Single(handler.RequestUris);
        Assert.Equal(
            "https://osrm.test/route/v1/driving/37.6173,55.7558;37.6110096,55.7583389",
            uri.GetLeftPart(UriPartial.Path));
        var query = QueryHelpers.ParseQuery(uri.Query);
        Assert.Equal("full", query["overview"].ToString());
        Assert.Equal("geojson", query["geometries"].ToString());
        Assert.Equal("true", query["steps"].ToString());
        Assert.Equal("false", query["alternatives"].ToString());
    }

    [Fact]
    public async Task Route_uses_custom_base_url_and_query_profile()
    {
        var handler = new StubHttpMessageHandler(_ =>
            StubHttpMessageHandler.JsonResponse("{\"code\":\"NoRoute\",\"routes\":[]}"));
        var provider = CreateProvider(
            handler,
            options =>
            {
                options.BaseUrl = "https://routing.example.test/osrm/";
                options.Profile = "foot";
            });

        var result = await provider.RouteAsync(
            CreateQuery() with { Profile = "foot" },
            CancellationToken.None);

        Assert.Null(result);
        var uri = Assert.Single(handler.RequestUris);
        Assert.Equal(
            "https://routing.example.test/osrm/route/v1/foot/37.6173,55.7558;37.6110096,55.7583389",
            uri.GetLeftPart(UriPartial.Path));
    }

    [Theory]
    [InlineData("NoRoute")]
    [InlineData("NoSegment")]
    public async Task Route_returns_null_when_osrm_reports_no_path(string code)
    {
        var handler = new StubHttpMessageHandler(_ =>
            StubHttpMessageHandler.JsonResponse($$"""{"code":"{{code}}","routes":[]}"""));
        var provider = CreateProvider(handler);

        var result = await provider.RouteAsync(CreateQuery(), CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task Route_maps_http_error_to_provider_error()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.BadGateway));
        var provider = CreateProvider(handler);

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            provider.RouteAsync(CreateQuery(), CancellationToken.None));

        Assert.Equal(502, exception.StatusCode);
        Assert.Equal("ROUTING_PROVIDER_ERROR", exception.Code);
    }

    [Fact]
    public async Task Route_maps_timeout_to_gateway_timeout()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromException<HttpResponseMessage>(new TaskCanceledException("timeout")));
        var provider = CreateProvider(handler);

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            provider.RouteAsync(CreateQuery(), CancellationToken.None));

        Assert.Equal(504, exception.StatusCode);
        Assert.Equal("ROUTING_TIMEOUT", exception.Code);
    }

    [Fact]
    public async Task Route_maps_rate_limit_to_busy_with_retry_after()
    {
        var handler = new StubHttpMessageHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(3));
            return response;
        });
        var provider = CreateProvider(handler);

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            provider.RouteAsync(CreateQuery(), CancellationToken.None));

        Assert.Equal(503, exception.StatusCode);
        Assert.Equal("ROUTING_BUSY", exception.Code);
        Assert.Equal(TimeSpan.FromSeconds(3), exception.RetryAfter);
    }

    private static OsrmRoutingProvider CreateProvider(
        StubHttpMessageHandler handler,
        Action<RoutingOptions>? configureOptions = null)
    {
        var options = new RoutingOptions
        {
            BaseUrl = "https://osrm.test/",
            Profile = "driving",
            TimeoutSeconds = 5,
        };
        configureOptions?.Invoke(options);
        var client = new HttpClient(handler);
        return new OsrmRoutingProvider(
            client,
            Options.Create(options),
            NullLogger<OsrmRoutingProvider>.Instance);
    }

    private static RoutingQuery CreateQuery() => new()
    {
        From = new Coordinates { Latitude = 55.7558, Longitude = 37.6173 },
        To = new Coordinates { Latitude = 55.7583389, Longitude = 37.6110096 },
        Profile = "driving",
    };
}
