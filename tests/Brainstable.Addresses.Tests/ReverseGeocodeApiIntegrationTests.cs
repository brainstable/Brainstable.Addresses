using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Geocoding;

namespace Brainstable.Addresses.Tests;

public sealed class ReverseGeocodeApiIntegrationTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public ReverseGeocodeApiIntegrationTests()
    {
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task Get_and_post_reverse_return_normalized_address_components_and_distance()
    {
        _factory.Geocoding.ReverseHandler = (_, _) =>
            Task.FromResult<GeocodingResult?>(CreateReverseResult());

        var response = await _client.GetAsync(
            "/api/v1/addresses/reverse?latitude=55.7579&longitude=37.6110");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        using (var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync()))
        {
            var root = document.RootElement;
            Assert.Equal(
                55.7579,
                root.GetProperty("queryCoordinates").GetProperty("latitude").GetDouble());
            Assert.Equal(
                37.611,
                root.GetProperty("queryCoordinates").GetProperty("longitude").GetDouble());
            Assert.Equal(
                55.7585665,
                root.GetProperty("coordinates").GetProperty("latitude").GetDouble());
            Assert.Equal(
                37.611717,
                root.GetProperty("coordinates").GetProperty("longitude").GetDouble());
            Assert.Equal("house", root.GetProperty("precision").GetString());
            Assert.Equal("nominatim", root.GetProperty("provider").GetString());
            Assert.Equal("431431981", root.GetProperty("providerPlaceId").GetString());
            Assert.Equal(
                "Центральный университет, 7, Тверская улица, Москва",
                root.GetProperty("matchedAddress").GetString());
            Assert.Equal(
                "435678, Россия, Тверской р-н, г. Москва, ул. Тверская, д. 7",
                root.GetProperty("normalizedAddress").GetString());
            Assert.Equal(
                "г. Москва",
                root.GetProperty("components").GetProperty("locality").GetString());
            Assert.Equal(
                "Тверской р-н",
                root.GetProperty("components").GetProperty("district").GetString());
            Assert.Equal(
                "ул. Тверская",
                root.GetProperty("components").GetProperty("street").GetString());
            Assert.Equal(
                "д. 7",
                root.GetProperty("components").GetProperty("house").GetString());
            Assert.Empty(root.GetProperty("warnings").EnumerateArray());
            Assert.InRange(root.GetProperty("distanceMeters").GetDouble(), 80, 95);
        }

        var postResponse = await _client.PostAsJsonAsync(
            "/api/v1/addresses/reverse",
            new { latitude = 55.7579, longitude = 37.611 });

        Assert.Equal(HttpStatusCode.OK, postResponse.StatusCode);
        Assert.Equal(2, _factory.Geocoding.ReverseRequests.Count);
        var request = _factory.Geocoding.ReverseRequests[1];
        Assert.Equal(55.7579, request.Latitude);
        Assert.Equal(37.611, request.Longitude);
    }

    [Fact]
    public async Task Reverse_validates_missing_and_out_of_range_coordinates()
    {
        var missing = await _client.GetAsync("/api/v1/addresses/reverse");

        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal("application/problem+json", missing.Content.Headers.ContentType?.MediaType);
        using (var document = JsonDocument.Parse(await missing.Content.ReadAsStringAsync()))
        {
            var root = document.RootElement;
            Assert.Equal("VALIDATION_ERROR", root.GetProperty("code").GetString());
            Assert.Equal(
                "Укажите широту.",
                root.GetProperty("errors").GetProperty("latitude").EnumerateArray().Single().GetString());
            Assert.Equal(
                "Укажите долготу.",
                root.GetProperty("errors").GetProperty("longitude").EnumerateArray().Single().GetString());
        }

        var range = await _client.GetAsync(
            "/api/v1/addresses/reverse?latitude=91&longitude=-181");

        Assert.Equal(HttpStatusCode.BadRequest, range.StatusCode);
        using (var document = JsonDocument.Parse(await range.Content.ReadAsStringAsync()))
        {
            var root = document.RootElement;
            Assert.Equal("VALIDATION_ERROR", root.GetProperty("code").GetString());
            Assert.Contains(
                "от −90 до 90",
                root.GetProperty("errors").GetProperty("latitude")[0].GetString());
            Assert.Contains(
                "от −180 до 180",
                root.GetProperty("errors").GetProperty("longitude")[0].GetString());
        }

        Assert.Empty(_factory.Geocoding.ReverseRequests);
    }

    [Fact]
    public async Task Reverse_returns_404_when_provider_does_not_find_address()
    {
        _factory.Geocoding.ReverseHandler = (_, _) => Task.FromResult<GeocodingResult?>(null);

        var response = await _client.GetAsync(
            "/api/v1/addresses/reverse?latitude=0&longitude=0");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("REVERSE_GEOCODING_NOT_FOUND", document.RootElement.GetProperty("code").GetString());
        Assert.Equal(404, document.RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Reverse_returns_422_when_provider_address_cannot_be_normalized()
    {
        _factory.Geocoding.ReverseHandler = (_, _) =>
            Task.FromResult<GeocodingResult?>(CreateReverseResult() with { AddressText = "ыыы" });

        var response = await _client.GetAsync(
            "/api/v1/addresses/reverse?latitude=55.7579&longitude=37.6110");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("REVERSE_GEOCODING_NOT_NORMALIZED", document.RootElement.GetProperty("code").GetString());
    }

    public void Dispose() => _factory.Dispose();

    private static GeocodingResult CreateReverseResult() => new()
    {
        Latitude = 55.7585665,
        Longitude = 37.6117170,
        Precision = GeocodePrecision.House,
        Provider = "nominatim",
        ProviderPlaceId = "431431981",
        MatchedAddress = "Центральный университет, 7, Тверская улица, Москва",
        AddressText = "435678, Россия, Москва, Тверской район, Тверская улица, д. 7",
    };
}
