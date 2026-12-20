using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Errors;
using Brainstable.Addresses.Geocoding;
using Brainstable.Addresses.Normalization;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Brainstable.Addresses.Tests;

public sealed class NominatimGeocodingProviderTests
{
    [Fact]
    public async Task Geocode_builds_expanded_query_and_selects_matching_house()
    {
        var responseJson = JsonSerializer.Serialize(new[]
        {
            Place(100, "55.0", "37.0", "house",
                new Dictionary<string, string>
                {
                    ["house_number"] = "14",
                    ["road"] = "Тверская улица",
                    ["city"] = "Москва",
                },
                "14, Тверская улица, Москва"),
            Place(200, "55.7583389", "37.6110096", "house",
                new Dictionary<string, string>
                {
                    ["house_number"] = "7",
                    ["road"] = "Тверская улица",
                    ["city"] = "Москва",
                },
                "Центральный телеграф, 7, Тверская улица, Москва"),
        });
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.JsonResponse(responseJson));
        var provider = CreateProvider(handler);

        var result = await provider.GeocodeAsync(
            CreateQuery("г Москва, ул Тверская, д 7"),
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("200", result.ProviderPlaceId);
        Assert.Equal(55.7583389, result.Latitude);
        Assert.Equal(37.6110096, result.Longitude);
        Assert.Equal(GeocodePrecision.House, result.Precision);
        Assert.Equal("nominatim", result.Provider);
        Assert.Equal("Центральный телеграф, 7, Тверская улица, Москва", result.MatchedAddress);

        var requestUri = Assert.Single(handler.RequestUris);
        var query = QueryHelpers.ParseQuery(requestUri.Query);
        Assert.Equal("Тверская улица, 7, Москва, Россия", query["q"].ToString());
        Assert.Equal("jsonv2", query["format"].ToString());
        Assert.Equal("1", query["addressdetails"].ToString());
        Assert.Equal("5", query["limit"].ToString());
        Assert.Equal("ru", query["accept-language"].ToString());
        Assert.Equal("ru", query["countrycodes"].ToString());
        Assert.False(query.ContainsKey("email"));
    }

    [Fact]
    public async Task Geocode_adds_contact_email_to_query_when_configured()
    {
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.JsonResponse("[]"));
        var provider = CreateProvider(handler, options => options.ContactEmail = "dev@example.test");

        var result = await provider.GeocodeAsync(CreateQuery("г. Москва"), CancellationToken.None);

        Assert.Null(result);
        var query = QueryHelpers.ParseQuery(Assert.Single(handler.RequestUris).Query);
        Assert.Equal("dev@example.test", query["email"].ToString());
    }

    [Fact]
    public async Task Geocode_falls_back_to_street_when_requested_house_is_not_found()
    {
        var handler = new StubHttpMessageHandler((_, callNumber) =>
        {
            var payload = callNumber == 1
                ? JsonSerializer.Serialize(new[]
                {
                    Place(100, "55.77", "37.59", "house",
                        new Dictionary<string, string>
                        {
                            ["house_number"] = "14",
                            ["road"] = "Тверская улица",
                            ["city"] = "Москва",
                        }),
                })
                : JsonSerializer.Serialize(new[]
                {
                    Place(300, "55.7603529", "37.6108684", "road",
                        new Dictionary<string, string>
                        {
                            ["road"] = "Тверская улица",
                            ["city"] = "Москва",
                        },
                        type: "primary",
                        displayName: "Тверская улица, Москва"),
                });

            return Task.FromResult(StubHttpMessageHandler.JsonResponse(payload));
        });
        var provider = CreateProvider(handler);

        var result = await provider.GeocodeAsync(
            CreateQuery("г. Москва, ул. Тверская, д. 10"),
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("300", result.ProviderPlaceId);
        Assert.Equal(GeocodePrecision.Street, result.Precision);
        Assert.Equal(2, handler.RequestUris.Count);
        Assert.Equal(
            "Тверская улица, 10, Москва, Россия",
            QueryHelpers.ParseQuery(handler.RequestUris[0].Query)["q"].ToString());
        Assert.Equal(
            "Тверская улица, Москва, Россия",
            QueryHelpers.ParseQuery(handler.RequestUris[1].Query)["q"].ToString());
    }

    [Fact]
    public async Task Fallback_selects_result_whose_road_matches_requested_street()
    {
        var handler = new StubHttpMessageHandler((_, callNumber) =>
        {
            var payload = callNumber == 1
                ? JsonSerializer.Serialize(new[]
                {
                    Place(100, "55.77", "37.59", "house",
                        new Dictionary<string, string>
                        {
                            ["house_number"] = "14",
                            ["road"] = "Тверская улица",
                        }),
                })
                : JsonSerializer.Serialize(new[]
                {
                    Place(350, "55.7796332", "37.6317532", "station",
                        new Dictionary<string, string>
                        {
                            ["road"] = "улица Гиляровского",
                            ["city"] = "Москва",
                        },
                        type: "station",
                        displayName: "Проспект Мира, метро"),
                    Place(360, "55.8130107", "37.6377761", "primary",
                        new Dictionary<string, string>
                        {
                            ["road"] = "проспект Мира",
                            ["city"] = "Москва",
                        },
                        type: "primary",
                        displayName: "проспект Мира, Москва"),
                });

            return Task.FromResult(StubHttpMessageHandler.JsonResponse(payload));
        });
        var provider = CreateProvider(handler);

        var result = await provider.GeocodeAsync(
            CreateQuery("г. Москва, проспект Мира, д. 10"),
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("360", result.ProviderPlaceId);
        Assert.Equal(55.8130107, result.Latitude);
        Assert.Equal(GeocodePrecision.Street, result.Precision);
    }

    [Fact]
    public async Task Geocode_retries_without_district_when_osm_uses_different_administrative_name()
    {
        var streetJson = JsonSerializer.Serialize(new[]
        {
            Place(410, "51.4361128", "42.1401431", "tertiary",
                new Dictionary<string, string>
                {
                    ["road"] = "Центральная улица",
                    ["city"] = "Чигорак",
                    ["state"] = "Воронежская область",
                    ["postcode"] = "397150",
                },
                type: "tertiary",
                displayName:
                    "Центральная улица, Чигорак, Борисоглебский городской округ, Воронежская область, Россия"),
        });
        var handler = new StubHttpMessageHandler((_, callNumber) =>
        {
            var payload = callNumber is 3 or 4 ? streetJson : "[]";
            return Task.FromResult(StubHttpMessageHandler.JsonResponse(payload));
        });
        var provider = CreateProvider(handler);

        var result = await provider.GeocodeAsync(
            CreateQuery(
                "397150, Воронежская обл., Борисоглебский р-н, с. Чигорак, " +
                "ул. Центральная, д. 3, к. 2"),
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("410", result.ProviderPlaceId);
        Assert.Equal(51.4361128, result.Latitude);
        Assert.Equal(42.1401431, result.Longitude);
        Assert.Equal(GeocodePrecision.Street, result.Precision);

        var queries = handler.RequestUris
            .Select(uri => QueryHelpers.ParseQuery(uri.Query)["q"].ToString())
            .ToArray();
        Assert.Equal(
            [
                "Центральная улица, 3, Чигорак, Борисоглебский район, Воронежская область, 397150, Россия",
                "Центральная улица, Чигорак, Борисоглебский район, Воронежская область, 397150, Россия",
                "Центральная улица, 3, Чигорак, Воронежская область, 397150, Россия",
                "Центральная улица, Чигорак, Воронежская область, 397150, Россия",
            ],
            queries);
    }

    [Fact]
    public async Task Geocode_caches_successful_result()
    {
        var responseJson = JsonSerializer.Serialize(new[]
        {
            Place(400, "55.7603529", "37.6108684", "primary",
                new Dictionary<string, string>
                {
                    ["road"] = "Тверская улица",
                    ["city"] = "Москва",
                },
                type: "primary"),
        });
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.JsonResponse(responseJson));
        var provider = CreateProvider(handler);
        var query = CreateQuery("г. Москва, ул. Тверская");

        var first = await provider.GeocodeAsync(query, CancellationToken.None);
        var second = await provider.GeocodeAsync(query, CancellationToken.None);

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal("400", first.ProviderPlaceId);
        Assert.Equal(first.Latitude, second.Latitude);
        Assert.Equal(first.Longitude, second.Longitude);
        Assert.Single(handler.RequestUris);
    }

    [Fact]
    public async Task Geocode_returns_null_when_provider_returns_no_places()
    {
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.JsonResponse("[]"));
        var provider = CreateProvider(handler);

        var result = await provider.GeocodeAsync(CreateQuery("г. Москва"), CancellationToken.None);

        Assert.Null(result);
        Assert.Single(handler.RequestUris);
    }

    [Fact]
    public async Task Geocode_returns_null_when_coordinates_are_invalid()
    {
        var payload = JsonSerializer.Serialize(new[]
        {
            Place(500, "not-a-number", "37.6", "city",
                new Dictionary<string, string> { ["city"] = "Москва" }),
        });
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.JsonResponse(payload));
        var provider = CreateProvider(handler);

        var result = await provider.GeocodeAsync(CreateQuery("г. Москва"), CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task DeterminePrecision_maps_nominatim_types()
    {
        var cases = new (Dictionary<string, object?> Place, GeocodePrecision Expected)[]
        {
            (Place(1, "55.7", "37.6", "house", new() { ["house_number"] = "7" }), GeocodePrecision.House),
            (Place(2, "55.7", "37.6", "primary", new() { ["road"] = "Тверская улица" }, type: "primary"), GeocodePrecision.Street),
            (Place(3, "55.7", "37.6", "city", new() { ["city"] = "Москва" }, type: "city"), GeocodePrecision.Locality),
            (Place(4, "55.7", "37.6", "suburb", new() { ["suburb"] = "Тверской район" }, type: "suburb"), GeocodePrecision.District),
            (Place(5, "55.7", "37.6", "state", new() { ["state"] = "Московская область" }, type: "state"), GeocodePrecision.Region),
            (Place(6, "55.7", "37.6", "country", new() { ["country"] = "Россия" }, type: "country"), GeocodePrecision.Country),
            (Place(7, "55.7", "37.6", "unknown", new(), type: "unknown"), GeocodePrecision.Unknown),
        };

        foreach (var (place, expected) in cases)
        {
            var handler = new StubHttpMessageHandler(_ =>
                StubHttpMessageHandler.JsonResponse(JsonSerializer.Serialize(new[] { place })));
            var provider = CreateProvider(handler);

            var result = await provider.GeocodeAsync(CreateQuery("г. Москва"), CancellationToken.None);

            Assert.NotNull(result);
            Assert.Equal(expected, result.Precision);
        }
    }

    [Fact]
    public async Task Geocode_maps_429_to_busy_error_with_retry_after()
    {
        var handler = new StubHttpMessageHandler(_ =>
        {
            var response = StubHttpMessageHandler.JsonResponse("[]", HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(2));
            return response;
        });
        var provider = CreateProvider(handler);

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            provider.GeocodeAsync(CreateQuery("г. Москва"), CancellationToken.None));

        Assert.Equal(503, exception.StatusCode);
        Assert.Equal("GEOCODING_BUSY", exception.Code);
        Assert.Equal(TimeSpan.FromSeconds(2), exception.RetryAfter);
    }

    [Fact]
    public async Task Geocode_maps_upstream_http_error_to_502()
    {
        var handler = new StubHttpMessageHandler(_ =>
            StubHttpMessageHandler.JsonResponse("error", HttpStatusCode.InternalServerError));
        var provider = CreateProvider(handler);

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            provider.GeocodeAsync(CreateQuery("г. Москва"), CancellationToken.None));

        Assert.Equal(502, exception.StatusCode);
        Assert.Equal("GEOCODING_PROVIDER_ERROR", exception.Code);
        Assert.Contains("500", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Geocode_maps_invalid_json_to_502()
    {
        var handler = new StubHttpMessageHandler(_ =>
            StubHttpMessageHandler.JsonResponse("{not-json"));
        var provider = CreateProvider(handler);

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            provider.GeocodeAsync(CreateQuery("г. Москва"), CancellationToken.None));

        Assert.Equal(502, exception.StatusCode);
        Assert.Equal("GEOCODING_PROVIDER_ERROR", exception.Code);
    }

    [Fact]
    public async Task Geocode_maps_network_error_to_503()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromException<HttpResponseMessage>(new HttpRequestException("network is down")));
        var provider = CreateProvider(handler);

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            provider.GeocodeAsync(CreateQuery("г. Москва"), CancellationToken.None));

        Assert.Equal(503, exception.StatusCode);
        Assert.Equal("GEOCODING_UNAVAILABLE", exception.Code);
        Assert.IsType<HttpRequestException>(exception.InnerException);
    }

    [Fact]
    public async Task Geocode_maps_timeout_to_504()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromException<HttpResponseMessage>(new TaskCanceledException("timeout")));
        var provider = CreateProvider(handler);

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            provider.GeocodeAsync(CreateQuery("г. Москва"), CancellationToken.None));

        Assert.Equal(504, exception.StatusCode);
        Assert.Equal("GEOCODING_TIMEOUT", exception.Code);
    }

    [Fact]
    public async Task Geocode_rethrows_caller_cancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromException<HttpResponseMessage>(new OperationCanceledException(cancellation.Token)));
        var provider = CreateProvider(handler);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            provider.GeocodeAsync(CreateQuery("г. Москва"), cancellation.Token));
    }

    [Fact]
    public async Task Rate_limiter_waits_between_consecutive_requests()
    {
        var options = Options.Create(new GeocodingOptions { MinRequestIntervalMilliseconds = 100 });
        using var limiter = new NominatimRateLimiter(options, TimeProvider.System);
        var stopwatch = Stopwatch.StartNew();

        await limiter.WaitAsync(CancellationToken.None);
        await limiter.WaitAsync(CancellationToken.None);
        await limiter.WaitAsync(CancellationToken.None);

        stopwatch.Stop();
        Assert.True(
            stopwatch.Elapsed >= TimeSpan.FromMilliseconds(170),
            $"Три запроса должны занимать не менее двух интервалов, фактически: {stopwatch.Elapsed}.");
    }

    [Fact]
    public async Task Rate_limiter_respects_cancellation_while_waiting()
    {
        var options = Options.Create(new GeocodingOptions { MinRequestIntervalMilliseconds = 3000 });
        using var limiter = new NominatimRateLimiter(options, TimeProvider.System);
        await limiter.WaitAsync(CancellationToken.None);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => limiter.WaitAsync(cancellation.Token));
    }

    [Fact]
    public async Task ReverseGeocode_builds_reverse_query_and_extracts_structured_address()
    {
        var address = new Dictionary<string, string>
        {
            ["amenity"] = "Центральный университет",
            ["house_number"] = "7",
            ["road"] = "Тверская улица",
            ["quarter"] = "58",
            ["suburb"] = "Тверской район",
            ["city"] = "Москва",
            ["state"] = "Москва",
            ["region"] = "Центральный федеральный округ",
            ["postcode"] = "435678",
            ["country"] = "Россия",
            ["country_code"] = "ru",
        };
        var payload = JsonSerializer.Serialize(Place(
            431431981,
            "55.7585665",
            "37.6117170",
            "amenity",
            address,
            "Центральный университет, 7, Тверская улица, 58, Тверской район, Москва, Россия",
            type: "university"));
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.JsonResponse(payload));
        var provider = CreateProvider(handler);

        var result = await provider.ReverseGeocodeAsync(
            new ReverseGeocodingQuery { Latitude = 55.7579, Longitude = 37.6110 },
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("431431981", result.ProviderPlaceId);
        Assert.Equal(55.7585665, result.Latitude);
        Assert.Equal(37.6117170, result.Longitude);
        Assert.Equal(GeocodePrecision.House, result.Precision);
        Assert.Equal("nominatim", result.Provider);
        Assert.Equal(
            "Центральный университет, 7, Тверская улица, 58, Тверской район, Москва, Россия",
            result.MatchedAddress);
        Assert.Equal(
            "435678, Россия, Москва, Тверской район, Тверская улица, д. 7",
            result.AddressText);

        var uri = Assert.Single(handler.RequestUris);
        Assert.EndsWith("/reverse", uri.AbsolutePath, StringComparison.Ordinal);
        var query = QueryHelpers.ParseQuery(uri.Query);
        Assert.Equal("55.7579", query["lat"].ToString());
        Assert.Equal("37.611", query["lon"].ToString());
        Assert.Equal("18", query["zoom"].ToString());
        Assert.Equal("jsonv2", query["format"].ToString());
        Assert.Equal("1", query["addressdetails"].ToString());
        Assert.Equal("ru", query["accept-language"].ToString());
        Assert.Equal("ru", query["countrycodes"].ToString());
        Assert.False(query.ContainsKey("email"));
    }

    [Fact]
    public async Task ReverseGeocode_returns_null_when_nominatim_cannot_geocode_point()
    {
        var handler = new StubHttpMessageHandler(_ =>
            StubHttpMessageHandler.JsonResponse("{\"error\":\"Unable to geocode\"}"));
        var provider = CreateProvider(handler);

        var result = await provider.ReverseGeocodeAsync(
            new ReverseGeocodingQuery { Latitude = 0, Longitude = 0 },
            CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task ReverseGeocode_uses_locality_type_from_osm_village_field()
    {
        var address = new Dictionary<string, string>
        {
            ["house_number"] = "1",
            ["road"] = "улица Ленина",
            ["village"] = "Селиваниха",
            ["county"] = "Минусинский муниципальный округ",
            ["state"] = "Красноярский край",
            ["region"] = "Сибирский федеральный округ",
            ["postcode"] = "662610",
            ["country"] = "Россия",
        };
        var payload = JsonSerializer.Serialize(Place(
            217194677,
            "53.6986780",
            "91.6043338",
            "building",
            address,
            "1, улица Ленина, Селиваниха, Минусинский муниципальный округ, Красноярский край, Россия"));
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.JsonResponse(payload));
        var provider = CreateProvider(handler);

        var result = await provider.ReverseGeocodeAsync(
            new ReverseGeocodingQuery { Latitude = 53.698707, Longitude = 91.604330 },
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(GeocodePrecision.House, result.Precision);
        Assert.Equal(
            "662610, Россия, Красноярский край, Минусинский муниципальный округ, " +
            "с. Селиваниха, улица Ленина, д. 1",
            result.AddressText);
    }

    [Fact]
    public async Task ReverseGeocode_caches_result_by_coordinates()
    {
        var payload = JsonSerializer.Serialize(Place(
            431431981,
            "55.7585665",
            "37.6117170",
            "house",
            new Dictionary<string, string>
            {
                ["house_number"] = "7",
                ["road"] = "Тверская улица",
                ["city"] = "Москва",
            }));
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.JsonResponse(payload));
        var provider = CreateProvider(handler);
        var query = new ReverseGeocodingQuery { Latitude = 55.7579, Longitude = 37.6110 };

        var first = await provider.ReverseGeocodeAsync(query, CancellationToken.None);
        var second = await provider.ReverseGeocodeAsync(query, CancellationToken.None);

        Assert.NotNull(first);
        Assert.Same(first, second);
        Assert.Single(handler.RequestUris);
    }

    private static NominatimGeocodingProvider CreateProvider(
        StubHttpMessageHandler handler,
        Action<GeocodingOptions>? configureOptions = null)
    {
        var options = new GeocodingOptions
        {
            BaseUrl = "https://nominatim.test/",
            UserAgent = "Brainstable.Addresses.Tests/1.0",
            Language = "ru",
            CountryCodes = "ru",
            TimeoutSeconds = 5,
            MinRequestIntervalMilliseconds = 0,
            CacheTtlMinutes = 60,
        };
        configureOptions?.Invoke(options);

        var wrappedOptions = Options.Create(options);
        var client = new HttpClient(handler);
        var cache = new MemoryCache(new MemoryCacheOptions());
        var limiter = new NominatimRateLimiter(wrappedOptions, TimeProvider.System);

        return new NominatimGeocodingProvider(
            client,
            wrappedOptions,
            limiter,
            cache,
            NullLogger<NominatimGeocodingProvider>.Instance);
    }

    private static GeocodingQuery CreateQuery(string address)
    {
        var normalized = new AddressNormalizer().Normalize(address);
        return new GeocodingQuery
        {
            NormalizedAddress = normalized.NormalizedAddress,
            Components = normalized.Components,
        };
    }

    private static Dictionary<string, object?> Place(
        long placeId,
        string latitude,
        string longitude,
        string addressType,
        Dictionary<string, string> address,
        string displayName = "Тестовый адрес",
        string? type = null) =>
        new()
        {
            ["place_id"] = placeId,
            ["lat"] = latitude,
            ["lon"] = longitude,
            ["display_name"] = displayName,
            ["addresstype"] = addressType,
            ["type"] = type ?? addressType,
            ["address"] = address,
        };
}
