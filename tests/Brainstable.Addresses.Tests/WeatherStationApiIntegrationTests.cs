using System.Net;
using System.Text.Json;

namespace Brainstable.Addresses.Tests;

public sealed class WeatherStationApiIntegrationTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public WeatherStationApiIntegrationTests()
    {
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task Weather_station_lookup_returns_russian_and_english_names_and_metadata()
    {
        var lookup = await _client.GetAsync("/api/v1/weather-stations/27612");

        Assert.Equal(HttpStatusCode.OK, lookup.StatusCode);
        Assert.Equal("application/json", lookup.Content.Headers.ContentType?.MediaType);
        using var document = JsonDocument.Parse(await lookup.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.Equal("27612", root.GetProperty("wmoId").GetString());
        var station = Assert.Single(root.GetProperty("stations").EnumerateArray());
        Assert.Equal("Москва", station.GetProperty("nameRu").GetString());
        Assert.Equal("Moscow", station.GetProperty("nameEn").GetString());
        Assert.Equal("Российская Федерация", station.GetProperty("countryRu").GetString());
        Assert.Equal(55.83, station.GetProperty("latitude").GetDouble());
        Assert.Equal(37.61, station.GetProperty("longitude").GetDouble());
        Assert.Equal(147, station.GetProperty("elevationMeters").GetDouble());
        Assert.Equal(
            "https://github.com/f2re/MeteoStantions",
            station.GetProperty("source").GetString());

        var status = await _client.GetAsync("/api/v1/weather-stations/status");
        Assert.Equal(HttpStatusCode.OK, status.StatusCode);
        using var statusDocument = JsonDocument.Parse(await status.Content.ReadAsStringAsync());
        Assert.Equal(16587, statusDocument.RootElement.GetProperty("stationCount").GetInt32());
        Assert.Equal(15528, statusDocument.RootElement.GetProperty("withRussianNameCount").GetInt32());
        Assert.Equal(3, statusDocument.RootElement.GetProperty("sources").GetArrayLength());
    }

    [Fact]
    public async Task Weather_station_lookup_validates_wmo_id_and_returns_not_found()
    {
        var invalid = await _client.GetAsync("/api/v1/weather-stations/1234");

        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using (var document = JsonDocument.Parse(await invalid.Content.ReadAsStringAsync()))
        {
            var root = document.RootElement;
            Assert.Equal("VALIDATION_ERROR", root.GetProperty("code").GetString());
            Assert.Contains(
                "пяти цифр",
                root.GetProperty("errors").GetProperty("wmoId")[0].GetString());
        }

        var missing = await _client.GetAsync("/api/v1/weather-stations/00000");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using (var document = JsonDocument.Parse(await missing.Content.ReadAsStringAsync()))
        {
            var root = document.RootElement;
            Assert.Equal("WEATHER_STATION_NOT_FOUND", root.GetProperty("code").GetString());
            Assert.Equal(404, root.GetProperty("status").GetInt32());
            Assert.Contains("00000", root.GetProperty("detail").GetString());
        }
    }

    [Fact]
    public async Task Weather_station_lookup_preserves_leading_zero_wmo_id()
    {
        var response = await _client.GetAsync("/api/v1/weather-stations/01001");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var station = Assert.Single(
            document.RootElement.GetProperty("stations").EnumerateArray());
        Assert.Equal("Ян-Майен", station.GetProperty("nameRu").GetString());
        Assert.Equal(-8.67, station.GetProperty("longitude").GetDouble());
    }

    public void Dispose() => _factory.Dispose();
}
