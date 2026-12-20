using Brainstable.Addresses.WeatherStations;

namespace Brainstable.Addresses.Tests;

public sealed class WeatherStationCatalogTests
{
    private readonly WeatherStationCatalog _catalog = new();

    [Fact]
    public async Task Lookup_returns_russian_and_english_names_and_metadata()
    {
        var response = await _catalog.LookupByWmoIdAsync("27612", CancellationToken.None);

        var station = Assert.Single(response.Stations);
        Assert.Equal("27612", station.WmoId);
        Assert.Equal("Москва", station.NameRu);
        Assert.Equal("Moscow", station.NameEn);
        Assert.Equal("Российская Федерация", station.CountryRu);
        Assert.Null(station.CountryEn);
        Assert.Equal(55.83, station.Latitude);
        Assert.Equal(37.61, station.Longitude);
        Assert.Equal(147, station.ElevationMeters);
        Assert.Equal("https://github.com/f2re/MeteoStantions", station.Source);
    }

    [Fact]
    public async Task Lookup_pads_wmo_id_and_normalizes_360_degree_longitude()
    {
        var response = await _catalog.LookupByWmoIdAsync("01001", CancellationToken.None);

        var station = Assert.Single(response.Stations);
        Assert.Equal("Ян-Майен", station.NameRu);
        Assert.Equal("Jan Mayen", station.NameEn);
        Assert.Equal("Норвегия", station.CountryRu);
        Assert.Equal(70.93, station.Latitude);
        Assert.Equal(-8.67, station.Longitude);
        Assert.Equal(10, station.ElevationMeters);
    }

    [Theory]
    [InlineData("04340", 70.4, -21.1, 41.0, "Cape Tobin Automated Reporting Station", "Greenland")]
    [InlineData("91758", -13.8, -171.1, null, "Faleolo Airport", "Samoa")]
    public async Task Lookup_repairs_meteomaps_coordinates_and_missing_altitude(
        string wmoId,
        double latitude,
        double longitude,
        double? elevation,
        string nameEn,
        string countryEn)
    {
        var response = await _catalog.LookupByWmoIdAsync(wmoId, CancellationToken.None);

        var station = Assert.Single(response.Stations);
        Assert.Null(station.NameRu);
        Assert.Equal(nameEn, station.NameEn);
        Assert.Equal(countryEn, station.CountryEn);
        Assert.Equal(latitude, station.Latitude);
        Assert.Equal(longitude, station.Longitude);
        Assert.Equal(elevation, station.ElevationMeters);
        Assert.Equal("http://meteomaps.ru/meteostation_codes.html", station.Source);
    }

    [Fact]
    public async Task Lookup_returns_empty_for_unknown_wmo_id()
    {
        var response = await _catalog.LookupByWmoIdAsync("00000", CancellationToken.None);

        Assert.Empty(response.Stations);
    }

    [Fact]
    public async Task Status_reports_embedded_dataset_statistics_and_source_families()
    {
        var status = await _catalog.GetStatusAsync(CancellationToken.None);

        Assert.Equal(16587, status.StationCount);
        Assert.Equal(15528, status.WithRussianNameCount);
        Assert.Equal(16558, status.WithEnglishNameCount);
        Assert.Equal(16061, status.WithElevationCount);
        Assert.Equal(3, status.Sources.Count);
        Assert.Equal(
            new Dictionary<string, int>
            {
                ["f2re/MeteoStantions (GitHub)"] = 15433,
                ["meteomaps.ru"] = 1138,
                ["ЕСИМО / РИХМИ-ВДЦ"] = 16,
            },
            status.Sources.ToDictionary(source => source.Source, source => source.Count));
    }
}
