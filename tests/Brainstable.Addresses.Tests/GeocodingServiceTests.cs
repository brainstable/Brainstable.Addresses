using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Errors;
using Brainstable.Addresses.Geocoding;
using Brainstable.Addresses.Normalization;

namespace Brainstable.Addresses.Tests;

public sealed class GeocodingServiceTests
{
    private readonly StubGeocodingProvider _provider = new();

    [Fact]
    public async Task Geocode_maps_provider_result_and_passes_normalized_query()
    {
        _provider.Handler = (_, _) => Task.FromResult<GeocodingResult?>(CreateResult(GeocodePrecision.House));
        var service = CreateService();

        var result = await service.GeocodeAsync(
            "г Москва, ул Тверская, д 7, кв 12",
            minPrecision: null,
            CancellationToken.None);

        Assert.Equal("г Москва, ул Тверская, д 7, кв 12", result.OriginalAddress);
        Assert.Equal("Россия, г. Москва, ул. Тверская, д. 7, кв. 12", result.NormalizedAddress);
        Assert.Equal("г. Москва", result.Components.Locality);
        Assert.Equal("ул. Тверская", result.Components.Street);
        Assert.Equal("д. 7", result.Components.House);
        Assert.Equal("кв. 12", result.Components.Apartment);
        Assert.Empty(result.Warnings);
        Assert.Equal(55.7583389, result.Coordinates.Latitude);
        Assert.Equal(37.6110096, result.Coordinates.Longitude);
        Assert.Equal(GeocodePrecision.House, result.Precision);
        Assert.Equal("nominatim", result.Provider);
        Assert.Equal("195632678", result.ProviderPlaceId);
        Assert.Equal("Центральный телеграф, 7, Тверская улица, Москва", result.MatchedAddress);

        var request = Assert.Single(_provider.Requests);
        Assert.Equal(result.NormalizedAddress, request.NormalizedAddress);
        Assert.Equal(result.Components, request.Components);
    }

    [Fact]
    public async Task Geocode_returns_normalizer_warnings()
    {
        _provider.Handler = (_, _) => Task.FromResult<GeocodingResult?>(CreateResult(GeocodePrecision.House));
        var service = CreateService();

        var result = await service.GeocodeAsync("Москва, Тверская, 7", null, CancellationToken.None);

        Assert.Equal(
            ["STREET_TYPE_ASSUMED", "HOUSE_TYPE_ASSUMED"],
            result.Warnings.Select(warning => warning.Code).ToArray());
    }

    [Theory]
    [InlineData(GeocodePrecision.House)]
    [InlineData(GeocodePrecision.Street)]
    [InlineData(GeocodePrecision.Unknown)]
    public async Task Geocode_accepts_result_when_minimum_precision_is_not_higher(GeocodePrecision minimum)
    {
        _provider.Handler = (_, _) => Task.FromResult<GeocodingResult?>(CreateResult(GeocodePrecision.House));
        var service = CreateService();

        var result = await service.GeocodeAsync("г. Москва, ул. Тверская, д. 7", minimum, CancellationToken.None);

        Assert.Equal(GeocodePrecision.House, result.Precision);
    }

    [Fact]
    public async Task Geocode_accepts_street_result_when_minimum_is_street()
    {
        _provider.Handler = (_, _) => Task.FromResult<GeocodingResult?>(CreateResult(GeocodePrecision.Street));
        var service = CreateService();

        var result = await service.GeocodeAsync("г. Москва, ул. Тверская", GeocodePrecision.Street, CancellationToken.None);

        Assert.Equal(GeocodePrecision.Street, result.Precision);
    }

    [Fact]
    public async Task Geocode_throws_422_when_result_is_less_precise_than_requested()
    {
        _provider.Handler = (_, _) => Task.FromResult<GeocodingResult?>(CreateResult(GeocodePrecision.Street));
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            service.GeocodeAsync("г. Москва, ул. Тверская, д. 7", GeocodePrecision.House, CancellationToken.None));

        Assert.Equal(422, exception.StatusCode);
        Assert.Equal("GEOCODING_PRECISION_TOO_LOW", exception.Code);
        Assert.Contains("улица", exception.Message, StringComparison.Ordinal);
        Assert.Contains("дом", exception.Message, StringComparison.Ordinal);
        Assert.Single(_provider.Requests);
    }

    [Fact]
    public async Task Geocode_throws_404_when_provider_returns_null()
    {
        _provider.Handler = (_, _) => Task.FromResult<GeocodingResult?>(null);
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            service.GeocodeAsync("г. Москва, ул. Несуществующая, д. 999", null, CancellationToken.None));

        Assert.Equal(404, exception.StatusCode);
        Assert.Equal("GEOCODING_NOT_FOUND", exception.Code);
    }

    [Fact]
    public async Task Geocode_throws_400_for_undefined_minimum_precision()
    {
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            service.GeocodeAsync("г. Москва, ул. Тверская, д. 7", (GeocodePrecision)999, CancellationToken.None));

        Assert.Equal(400, exception.StatusCode);
        Assert.Equal("INVALID_MIN_PRECISION", exception.Code);
        Assert.Empty(_provider.Requests);
    }

    [Fact]
    public async Task Geocode_does_not_call_provider_for_unrecognized_address()
    {
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            service.GeocodeAsync("ыыы", null, CancellationToken.None));

        Assert.Equal(422, exception.StatusCode);
        Assert.Equal("ADDRESS_NOT_RECOGNIZED", exception.Code);
        Assert.Empty(_provider.Requests);
    }

    private GeocodingService CreateService() => new(new AddressNormalizer(), _provider);

    private static GeocodingResult CreateResult(GeocodePrecision precision) => new()
    {
        Latitude = 55.7583389,
        Longitude = 37.6110096,
        Precision = precision,
        Provider = "nominatim",
        ProviderPlaceId = "195632678",
        MatchedAddress = "Центральный телеграф, 7, Тверская улица, Москва",
    };
}
