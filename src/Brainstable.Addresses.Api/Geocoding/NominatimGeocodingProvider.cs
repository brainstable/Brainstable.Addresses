using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Errors;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Brainstable.Addresses.Geocoding;

/// <summary>Геокодирование через Nominatim (OpenStreetMap) с кэшированием и ограничением частоты запросов.</summary>
public sealed class NominatimGeocodingProvider : IGeocodingProvider
{
    private const string ProviderName = "nominatim";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly HttpClient _httpClient;
    private readonly GeocodingOptions _options;
    private readonly NominatimRateLimiter _rateLimiter;
    private readonly IMemoryCache _cache;
    private readonly ILogger<NominatimGeocodingProvider> _logger;

    public NominatimGeocodingProvider(
        HttpClient httpClient,
        IOptions<GeocodingOptions> options,
        NominatimRateLimiter rateLimiter,
        IMemoryCache cache,
        ILogger<NominatimGeocodingProvider> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _rateLimiter = rateLimiter;
        _cache = cache;
        _logger = logger;
    }

    public async Task<GeocodingResult?> GeocodeAsync(
        GeocodingQuery query,
        CancellationToken cancellationToken)
    {
        var cacheKey = $"geocoding:nominatim:v2:{query.NormalizedAddress.ToLowerInvariant()}";
        if (_options.CacheTtlMinutes > 0 &&
            _cache.TryGetValue(cacheKey, out GeocodingResult? cached) &&
            cached is not null)
        {
            _logger.LogDebug("Результат геокодирования взят из кэша.");
            return cached;
        }

        var expectedHouse = NominatimQueryBuilder.ExtractExpectedHouseNumber(query.Components.House);
        var expectedStreet = NominatimQueryBuilder.ExtractExpectedStreetName(query.Components.Street);

        var result = await SearchWithFallbacksAsync(
            query.Components,
            expectedHouse,
            expectedStreet,
            cancellationToken);

        if (result is null)
        {
            return null;
        }

        if (_options.CacheTtlMinutes > 0)
        {
            _cache.Set(cacheKey, result, TimeSpan.FromMinutes(_options.CacheTtlMinutes));
        }

        return result;
    }

    public async Task<GeocodingResult?> ReverseGeocodeAsync(
        ReverseGeocodingQuery query,
        CancellationToken cancellationToken)
    {
        var cacheKey =
            $"reverse-geocoding:nominatim:v1:" +
            $"{query.Latitude.ToString("R", CultureInfo.InvariantCulture)}:" +
            $"{query.Longitude.ToString("R", CultureInfo.InvariantCulture)}";
        if (_options.CacheTtlMinutes > 0 &&
            _cache.TryGetValue(cacheKey, out GeocodingResult? cached) &&
            cached is not null)
        {
            _logger.LogDebug("Результат обратного геокодирования взят из кэша.");
            return cached;
        }

        var place = await FetchJsonAsync<NominatimPlace>(
            BuildReverseRequestUri(query.Latitude, query.Longitude),
            cancellationToken);
        if (place is null || !string.IsNullOrWhiteSpace(place.Error))
        {
            return null;
        }

        var mapped = Map(place);
        if (mapped is null)
        {
            return null;
        }

        var result = mapped with { AddressText = ComposeAddressText(place.Address) };
        if (_options.CacheTtlMinutes > 0)
        {
            _cache.Set(cacheKey, result, TimeSpan.FromMinutes(_options.CacheTtlMinutes));
        }

        return result;
    }

    /// <summary>
    /// Выполняет поиск от самого точного варианта к более простым. Если полный запрос
    /// не дал результата, пробуем убрать дом, затем административные компоненты,
    /// которые в OSM могут называться иначе (например, район и городской округ).
    /// </summary>
    private async Task<GeocodingResult?> SearchWithFallbacksAsync(
        AddressComponents components,
        string? expectedHouse,
        string? expectedStreet,
        CancellationToken cancellationToken)
    {
        var attemptedQueries = new HashSet<string>(StringComparer.Ordinal);

        foreach (var variant in GetQueryVariants(components))
        {
            var queryWithHouse = NominatimQueryBuilder.Build(variant, includeHouse: true);

            if (expectedHouse is not null && attemptedQueries.Add(queryWithHouse))
            {
                var withHouse = await ExecuteSearchAsync(
                    queryWithHouse,
                    expectedHouse,
                    expectedStreet,
                    cancellationToken);

                if (withHouse is not null)
                {
                    return withHouse;
                }
            }

            var queryWithoutHouse = NominatimQueryBuilder.Build(variant, includeHouse: false);
            if (!attemptedQueries.Add(queryWithoutHouse))
            {
                continue;
            }

            if (expectedHouse is not null)
            {
                _logger.LogDebug(
                    "Точный номер дома не сопоставлен; повторяем запрос без номера дома: {Query}",
                    queryWithoutHouse);
            }

            var withoutHouse = await ExecuteSearchAsync(
                queryWithoutHouse,
                expectedHouse: null,
                expectedStreet,
                cancellationToken);

            if (withoutHouse is not null)
            {
                return withoutHouse;
            }
        }

        return null;
    }

    private static IEnumerable<AddressComponents> GetQueryVariants(AddressComponents components)
    {
        yield return components;

        var withoutAdministrativeDetails = components;

        if (withoutAdministrativeDetails.District is not null)
        {
            withoutAdministrativeDetails = withoutAdministrativeDetails with { District = null };
            yield return withoutAdministrativeDetails;
        }

        if (withoutAdministrativeDetails.PostalCode is not null)
        {
            withoutAdministrativeDetails = withoutAdministrativeDetails with { PostalCode = null };
            yield return withoutAdministrativeDetails;
        }

        if (withoutAdministrativeDetails.Region is not null)
        {
            withoutAdministrativeDetails = withoutAdministrativeDetails with { Region = null };
            yield return withoutAdministrativeDetails;
        }
    }

    private async Task<GeocodingResult?> ExecuteSearchAsync(
        string queryText,
        string? expectedHouse,
        string? expectedStreet,
        CancellationToken cancellationToken)
    {
        var places = await FetchAsync(queryText, cancellationToken);
        var mapped = new List<MappedPlace>(places.Length);

        foreach (var place in places)
        {
            var result = Map(place);
            if (result is null)
            {
                continue;
            }

            var houseNumber = GetAddressValue(place.Address, "house_number");
            var road = GetAddressValue(place.Address, "road");
            mapped.Add(new MappedPlace(result, houseNumber, road));
        }

        if (mapped.Count == 0)
        {
            return null;
        }

        if (expectedHouse is not null)
        {
            var match = mapped.FirstOrDefault(candidate =>
                NominatimQueryBuilder.HouseMatches(candidate.HouseNumber, expectedHouse) &&
                NominatimQueryBuilder.StreetMatches(candidate.Road, expectedStreet));

            match ??= mapped.FirstOrDefault(candidate =>
                NominatimQueryBuilder.HouseMatches(candidate.HouseNumber, expectedHouse));

            return match is null
                ? null
                : match.Result with { Precision = GeocodePrecision.House };
        }

        if (expectedStreet is not null)
        {
            var streetMatch = mapped.FirstOrDefault(candidate =>
                NominatimQueryBuilder.StreetMatches(candidate.Road, expectedStreet));

            if (streetMatch is not null)
            {
                return streetMatch.Result;
            }

            // Если улицу сопоставить не удалось, принимаем только результат ниже уровнем улицы.
            return mapped.FirstOrDefault(candidate =>
                candidate.Result.Precision < GeocodePrecision.Street)?.Result;
        }

        return mapped[0].Result;
    }

    private async Task<NominatimPlace[]> FetchAsync(string queryText, CancellationToken cancellationToken)
    {
        var places = await FetchJsonAsync<NominatimPlace[]>(
            BuildRequestUri(queryText),
            cancellationToken);
        return places ?? [];
    }

    private async Task<T?> FetchJsonAsync<T>(Uri requestUri, CancellationToken cancellationToken)
    {
        await _rateLimiter.WaitAsync(cancellationToken);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
            using var response = await _httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                timeoutCts.Token);

            if (!response.IsSuccessStatusCode)
            {
                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    var retryAfter = GetRetryAfter(response);
                    _logger.LogWarning(
                        "Nominatim ограничил частоту запросов. Повтор через {RetryAfterSeconds} с.",
                        Math.Ceiling(retryAfter.TotalSeconds));
                    throw new ApiException(
                        StatusCodes.Status503ServiceUnavailable,
                        "GEOCODING_BUSY",
                        "Геокодер временно недоступен",
                        "Геокодер ограничил частоту запросов. Повторите запрос позже.",
                        retryAfter);
                }

                _logger.LogWarning(
                    "Nominatim вернул HTTP {StatusCode} на запрос геокодирования.",
                    (int)response.StatusCode);
                throw new ApiException(
                    StatusCodes.Status502BadGateway,
                    "GEOCODING_PROVIDER_ERROR",
                    "Ошибка геокодера",
                    $"Геокодер вернул HTTP {(int)response.StatusCode}.");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token);
            return await JsonSerializer.DeserializeAsync<T>(
                stream,
                JsonOptions,
                timeoutCts.Token);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning(
                "Геокодер не ответил за {TimeoutSeconds} с.",
                _options.TimeoutSeconds);
            throw new ApiException(
                StatusCodes.Status504GatewayTimeout,
                "GEOCODING_TIMEOUT",
                "Геокодер не ответил вовремя",
                "Геокодер не ответил за отведённое время. Повторите запрос позже.");
        }
        catch (HttpRequestException exception)
        {
            _logger.LogWarning(exception, "Не удалось подключиться к Nominatim.");
            throw new ApiException(
                StatusCodes.Status503ServiceUnavailable,
                "GEOCODING_UNAVAILABLE",
                "Геокодер недоступен",
                "Не удалось подключиться к сервису геокодирования. Повторите запрос позже.",
                innerException: exception);
        }
        catch (IOException exception)
        {
            _logger.LogWarning(exception, "Ошибка ввода-вывода при обращении к Nominatim.");
            throw new ApiException(
                StatusCodes.Status503ServiceUnavailable,
                "GEOCODING_UNAVAILABLE",
                "Геокодер недоступен",
                "Не удалось получить ответ сервиса геокодирования. Повторите запрос позже.",
                innerException: exception);
        }
        catch (JsonException exception)
        {
            _logger.LogWarning(exception, "Nominatim вернул некорректный JSON.");
            throw new ApiException(
                StatusCodes.Status502BadGateway,
                "GEOCODING_PROVIDER_ERROR",
                "Ошибка геокодера",
                "Геокодер вернул ответ в неожиданном формате.",
                innerException: exception);
        }
    }

    private Uri BuildRequestUri(string queryText)
    {
        var baseUrl = _options.BaseUrl.EndsWith('/') ? _options.BaseUrl : $"{_options.BaseUrl}/";
        var searchUri = new Uri(new Uri(baseUrl, UriKind.Absolute), "search");
        var query = new List<string>
        {
            "format=jsonv2",
            "addressdetails=1",
            "limit=5",
            "dedupe=1",
            $"q={Uri.EscapeDataString(queryText)}",
        };

        if (!string.IsNullOrWhiteSpace(_options.Language))
        {
            query.Add($"accept-language={Uri.EscapeDataString(_options.Language)}");
        }

        if (!string.IsNullOrWhiteSpace(_options.CountryCodes))
        {
            query.Add($"countrycodes={Uri.EscapeDataString(_options.CountryCodes)}");
        }

        if (!string.IsNullOrWhiteSpace(_options.ContactEmail))
        {
            query.Add($"email={Uri.EscapeDataString(_options.ContactEmail)}");
        }

        var separator = string.IsNullOrEmpty(searchUri.Query) ? "?" : "&";
        return new Uri($"{searchUri.AbsoluteUri}{separator}{string.Join('&', query)}");
    }

    private Uri BuildReverseRequestUri(double latitude, double longitude)
    {
        var baseUrl = _options.BaseUrl.EndsWith('/') ? _options.BaseUrl : $"{_options.BaseUrl}/";
        var reverseUri = new Uri(new Uri(baseUrl, UriKind.Absolute), "reverse");
        var query = new List<string>
        {
            "format=jsonv2",
            "addressdetails=1",
            $"lat={Uri.EscapeDataString(latitude.ToString("R", CultureInfo.InvariantCulture))}",
            $"lon={Uri.EscapeDataString(longitude.ToString("R", CultureInfo.InvariantCulture))}",
            "zoom=18",
        };

        if (!string.IsNullOrWhiteSpace(_options.Language))
        {
            query.Add($"accept-language={Uri.EscapeDataString(_options.Language)}");
        }

        if (!string.IsNullOrWhiteSpace(_options.CountryCodes))
        {
            query.Add($"countrycodes={Uri.EscapeDataString(_options.CountryCodes)}");
        }

        if (!string.IsNullOrWhiteSpace(_options.ContactEmail))
        {
            query.Add($"email={Uri.EscapeDataString(_options.ContactEmail)}");
        }

        var separator = string.IsNullOrEmpty(reverseUri.Query) ? "?" : "&";
        return new Uri($"{reverseUri.AbsoluteUri}{separator}{string.Join('&', query)}");
    }

    private static GeocodingResult? Map(NominatimPlace place)
    {
        if (!double.TryParse(place.Latitude, NumberStyles.Float, CultureInfo.InvariantCulture, out var latitude) ||
            !double.TryParse(place.Longitude, NumberStyles.Float, CultureInfo.InvariantCulture, out var longitude) ||
            !double.IsFinite(latitude) ||
            !double.IsFinite(longitude) ||
            latitude is < -90 or > 90 ||
            longitude is < -180 or > 180)
        {
            return null;
        }

        return new GeocodingResult
        {
            Latitude = latitude,
            Longitude = longitude,
            Precision = DeterminePrecision(place),
            Provider = ProviderName,
            ProviderPlaceId = place.PlaceId.ToString(CultureInfo.InvariantCulture),
            MatchedAddress = place.DisplayName ?? string.Empty,
        };
    }

    private static string? ComposeAddressText(Dictionary<string, string>? address)
    {
        if (address is null)
        {
            return null;
        }

        var parts = new List<string>();

        void AddPart(string? value)
        {
            var trimmed = value?.Trim();
            if (!string.IsNullOrWhiteSpace(trimmed) &&
                !parts.Contains(trimmed, StringComparer.OrdinalIgnoreCase))
            {
                parts.Add(trimmed);
            }
        }

        void AddLocality()
        {
            (string Key, string Prefix)[] candidates =
            [
                ("city", "г."),
                ("town", "г."),
                ("village", "с."),
                ("hamlet", "д."),
                ("isolated_dwelling", "д."),
                ("locality", "нп."),
            ];

            foreach (var (key, prefix) in candidates)
            {
                var value = GetAddressValue(address, key);
                if (value is null)
                {
                    continue;
                }

                // Регион и город могут называться одинаково (например, Москва).
                if (prefix == "г." &&
                    parts.Any(part => string.Equals(part, value, StringComparison.OrdinalIgnoreCase)))
                {
                    return;
                }

                AddPart($"{prefix} {value}");
                return;
            }
        }

        AddPart(GetAddressValue(address, "postcode"));
        AddPart(GetAddressValue(address, "country"));
        AddPart(GetFirstAddressValue(address, "state", "province", "oblast"));
        AddPart(GetFirstAddressValue(address, "city_district", "district", "county", "suburb"));
        AddLocality();
        AddPart(GetFirstAddressValue(address, "road", "pedestrian"));

        var houseNumber = GetAddressValue(address, "house_number");
        if (houseNumber is not null)
        {
            AddPart($"д. {houseNumber}");
        }

        return parts.Count >= 2 ? string.Join(", ", parts) : null;
    }

    private static GeocodePrecision DeterminePrecision(NominatimPlace place)
    {
        var address = place.Address;
        var type = (place.AddressType ?? place.Type ?? string.Empty).Trim().ToLowerInvariant();

        if (HasAddressValue(address, "house_number") ||
            type is "house" or "building" or "apartments" or "household")
        {
            return GeocodePrecision.House;
        }

        if (HasAddressValue(address, "road") ||
            type is "road" or "pedestrian" or "residential" or "living_street" or "footway"
                or "cycleway" or "path" or "service" or "unclassified" or "track" or "primary"
                or "secondary" or "tertiary" or "trunk" or "motorway" or "construction"
                or "square" or "plaza" or "bridge" or "steps")
        {
            return GeocodePrecision.Street;
        }

        if (type is "city" or "town" or "village" or "hamlet" or "municipality" or "locality"
            or "isolated_dwelling" or "allotments")
        {
            return GeocodePrecision.Locality;
        }

        if (type is "suburb" or "city_district" or "district" or "borough" or "quarter"
            or "neighbourhood" or "county")
        {
            return GeocodePrecision.District;
        }

        if (type is "state" or "region" or "province" or "oblast")
        {
            return GeocodePrecision.Region;
        }

        if (type == "country")
        {
            return GeocodePrecision.Country;
        }

        if (HasAddressValue(address, "city") ||
            HasAddressValue(address, "town") ||
            HasAddressValue(address, "village") ||
            HasAddressValue(address, "hamlet"))
        {
            return GeocodePrecision.Locality;
        }

        if (HasAddressValue(address, "state"))
        {
            return GeocodePrecision.Region;
        }

        return GeocodePrecision.Unknown;
    }

    private static string? GetAddressValue(Dictionary<string, string>? address, string key) =>
        address is not null && address.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : null;

    private static string? GetFirstAddressValue(
        Dictionary<string, string>? address,
        params string[] keys)
    {
        foreach (var key in keys)
        {
            var value = GetAddressValue(address, key);
            if (value is not null)
            {
                return value;
            }
        }

        return null;
    }

    private static bool HasAddressValue(Dictionary<string, string>? address, string key) =>
        GetAddressValue(address, key) is not null;

    private static TimeSpan GetRetryAfter(HttpResponseMessage response)
    {
        var retryAfter = response.Headers.RetryAfter;
        if (retryAfter?.Delta is { } delta && delta > TimeSpan.Zero)
        {
            return delta;
        }

        if (retryAfter?.Date is { } date)
        {
            var difference = date - DateTimeOffset.UtcNow;
            if (difference > TimeSpan.Zero)
            {
                return difference;
            }
        }

        return TimeSpan.FromSeconds(1);
    }

    private sealed record MappedPlace(GeocodingResult Result, string? HouseNumber, string? Road);
}

internal sealed class NominatimPlace
{
    [JsonPropertyName("place_id")]
    public long PlaceId { get; set; }

    [JsonPropertyName("lat")]
    public string? Latitude { get; set; }

    [JsonPropertyName("lon")]
    public string? Longitude { get; set; }

    [JsonPropertyName("display_name")]
    public string? DisplayName { get; set; }

    [JsonPropertyName("addresstype")]
    public string? AddressType { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("address")]
    public Dictionary<string, string>? Address { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}
