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

    [Fact]
    public async Task ReverseGeocode_maps_provider_result_and_normalizes_structured_address()
    {
        _provider.ReverseHandler = (_, _) => Task.FromResult<GeocodingResult?>(new GeocodingResult
        {
            Latitude = 55.7585665,
            Longitude = 37.6117170,
            Precision = GeocodePrecision.House,
            Provider = "nominatim",
            ProviderPlaceId = "431431981",
            MatchedAddress = "Центральный университет, 7, Тверская улица, Москва",
            AddressText = "435678, Россия, Москва, Тверской район, Тверская улица, д. 7",
        });
        var service = CreateService();

        var result = await service.ReverseGeocodeAsync(55.7579, 37.6110, CancellationToken.None);

        Assert.Equal(55.7579, result.QueryCoordinates.Latitude);
        Assert.Equal(37.6110, result.QueryCoordinates.Longitude);
        Assert.Equal(55.7585665, result.Coordinates.Latitude);
        Assert.Equal(37.6117170, result.Coordinates.Longitude);
        Assert.Equal(GeocodePrecision.House, result.Precision);
        Assert.Equal("nominatim", result.Provider);
        Assert.Equal("431431981", result.ProviderPlaceId);
        Assert.Equal("Центральный университет, 7, Тверская улица, Москва", result.MatchedAddress);
        Assert.Equal(
            "435678, Россия, Тверской р-н, г. Москва, ул. Тверская, д. 7",
            result.NormalizedAddress);
        Assert.Equal("г. Москва", result.Components.Locality);
        Assert.Equal("Тверской р-н", result.Components.District);
        Assert.Equal("ул. Тверская", result.Components.Street);
        Assert.Equal("д. 7", result.Components.House);
        Assert.Empty(result.Warnings);
        Assert.InRange(result.DistanceMeters!.Value, 80, 95);

        var request = Assert.Single(_provider.ReverseRequests);
        Assert.Equal(55.7579, request.Latitude);
        Assert.Equal(37.6110, request.Longitude);
        Assert.Empty(_provider.Requests);
    }

    [Fact]
    public async Task ReverseGeocode_falls_back_to_matched_address_when_address_text_is_missing()
    {
        _provider.ReverseHandler = (_, _) => Task.FromResult<GeocodingResult?>(
            CreateResult(GeocodePrecision.Street) with
            {
                MatchedAddress = "Тверская улица, Москва, Россия",
            });
        var service = CreateService();

        var result = await service.ReverseGeocodeAsync(55.7583389, 37.6110096, CancellationToken.None);

        Assert.Equal("Россия, г. Москва, ул. Тверская", result.NormalizedAddress);
        Assert.Equal("ул. Тверская", result.Components.Street);
    }

    [Fact]
    public async Task ReverseGeocode_keeps_village_type_from_osm_and_does_not_assume_city()
    {
        _provider.ReverseHandler = (_, _) => Task.FromResult<GeocodingResult?>(new GeocodingResult
        {
            Latitude = 53.6986780,
            Longitude = 91.6043338,
            Precision = GeocodePrecision.House,
            Provider = "nominatim",
            ProviderPlaceId = "217194677",
            MatchedAddress =
                "1, улица Ленина, Селиваниха, Минусинский муниципальный округ, Красноярский край, Россия",
            AddressText =
                "662610, Россия, Красноярский край, Минусинский муниципальный округ, " +
                "с. Селиваниха, улица Ленина, д. 1",
        });
        var service = CreateService();

        var result = await service.ReverseGeocodeAsync(53.698707, 91.604330, CancellationToken.None);

        Assert.Equal(
            "662610, Россия, Красноярский край, м.о. Минусинский, " +
            "с. Селиваниха, ул. Ленина, д. 1",
            result.NormalizedAddress);
        Assert.Equal("с. Селиваниха", result.Components.Locality);
        Assert.Equal("м.о. Минусинский", result.Components.District);
        Assert.Equal("Красноярский край", result.Components.Region);
        Assert.Empty(result.Warnings);
        Assert.DoesNotContain(
            result.Warnings,
            warning => warning.Code == "LOCALITY_TYPE_ASSUMED");
    }

    [Fact]
    public async Task ReverseGeocode_throws_404_when_provider_returns_null()
    {
        _provider.ReverseHandler = (_, _) => Task.FromResult<GeocodingResult?>(null);
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            service.ReverseGeocodeAsync(0, 0, CancellationToken.None));

        Assert.Equal(404, exception.StatusCode);
        Assert.Equal("REVERSE_GEOCODING_NOT_FOUND", exception.Code);
        Assert.Single(_provider.ReverseRequests);
    }

    [Theory]
    [InlineData(-90.1, 0)]
    [InlineData(90.1, 0)]
    [InlineData(0, -180.1)]
    [InlineData(0, 180.1)]
    [InlineData(double.NaN, 0)]
    [InlineData(0, double.PositiveInfinity)]
    public async Task ReverseGeocode_throws_400_for_invalid_coordinates(double latitude, double longitude)
    {
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            service.ReverseGeocodeAsync(latitude, longitude, CancellationToken.None));

        Assert.Equal(400, exception.StatusCode);
        Assert.Equal("INVALID_COORDINATES", exception.Code);
        Assert.Empty(_provider.ReverseRequests);
    }

    [Fact]
    public async Task ReverseGeocode_throws_422_when_provider_address_cannot_be_normalized()
    {
        _provider.ReverseHandler = (_, _) => Task.FromResult<GeocodingResult?>(
            CreateResult(GeocodePrecision.Unknown) with
            {
                AddressText = "ыыы",
            });
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            service.ReverseGeocodeAsync(55.7579, 37.6110, CancellationToken.None));

        Assert.Equal(422, exception.StatusCode);
        Assert.Equal("REVERSE_GEOCODING_NOT_NORMALIZED", exception.Code);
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
