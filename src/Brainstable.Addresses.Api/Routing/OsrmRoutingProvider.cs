using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Errors;
using Microsoft.Extensions.Options;

namespace Brainstable.Addresses.Routing;

/// <summary>Маршрутизация через OSRM с настраиваемым базовым URL.</summary>
public sealed class OsrmRoutingProvider : IRoutingProvider
{
    private const string ProviderName = "osrm";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly HttpClient _httpClient;
    private readonly RoutingOptions _options;
    private readonly ILogger<OsrmRoutingProvider> _logger;

    public OsrmRoutingProvider(
        HttpClient httpClient,
        IOptions<RoutingOptions> options,
        ILogger<OsrmRoutingProvider> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<RouteResponse?> RouteAsync(
        RoutingQuery query,
        CancellationToken cancellationToken)
    {
        var requestUri = BuildRequestUri(query);
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));

        try
        {
            using var response = await _httpClient.GetAsync(
                requestUri,
                HttpCompletionOption.ResponseHeadersRead,
                timeoutCts.Token);

            if (!response.IsSuccessStatusCode)
            {
                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    var retryAfter = GetRetryAfter(response);
                    _logger.LogWarning(
                        "OSRM ограничил частоту запросов. Повтор через {RetryAfterSeconds} с.",
                        Math.Ceiling(retryAfter.TotalSeconds));
                    throw new ApiException(
                        StatusCodes.Status503ServiceUnavailable,
                        "ROUTING_BUSY",
                        "Маршрутизатор временно недоступен",
                        "Сервис маршрутизации ограничил частоту запросов. Повторите запрос позже.",
                        retryAfter);
                }

                _logger.LogWarning(
                    "OSRM вернул HTTP {StatusCode} на запрос маршрута.",
                    (int)response.StatusCode);
                throw new ApiException(
                    StatusCodes.Status502BadGateway,
                    "ROUTING_PROVIDER_ERROR",
                    "Ошибка маршрутизатора",
                    $"Маршрутизатор вернул HTTP {(int)response.StatusCode}.");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token);
            var payload = await JsonSerializer.DeserializeAsync<OsrmRouteResponse>(
                stream,
                JsonOptions,
                timeoutCts.Token);
            return Map(payload, query);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning(
                "OSRM не ответил за {TimeoutSeconds} с.",
                _options.TimeoutSeconds);
            throw new ApiException(
                StatusCodes.Status504GatewayTimeout,
                "ROUTING_TIMEOUT",
                "Маршрутизатор не ответил вовремя",
                "Маршрутизатор не ответил за отведённое время. Повторите запрос позже.");
        }
        catch (HttpRequestException exception)
        {
            _logger.LogWarning(exception, "Не удалось подключиться к OSRM.");
            throw new ApiException(
                StatusCodes.Status503ServiceUnavailable,
                "ROUTING_UNAVAILABLE",
                "Маршрутизатор недоступен",
                "Не удалось подключиться к сервису маршрутизации. Повторите запрос позже.",
                innerException: exception);
        }
        catch (IOException exception)
        {
            _logger.LogWarning(exception, "Ошибка ввода-вывода при обращении к OSRM.");
            throw new ApiException(
                StatusCodes.Status503ServiceUnavailable,
                "ROUTING_UNAVAILABLE",
                "Маршрутизатор недоступен",
                "Не удалось получить ответ сервиса маршрутизации. Повторите запрос позже.",
                innerException: exception);
        }
        catch (JsonException exception)
        {
            _logger.LogWarning(exception, "OSRM вернул некорректный JSON.");
            throw new ApiException(
                StatusCodes.Status502BadGateway,
                "ROUTING_PROVIDER_ERROR",
                "Ошибка маршрутизатора",
                "Маршрутизатор вернул ответ в неожиданном формате.",
                innerException: exception);
        }
    }

    private Uri BuildRequestUri(RoutingQuery query)
    {
        var baseUrl = _options.BaseUrl.TrimEnd('/');
        var profile = Uri.EscapeDataString(query.Profile);
        var coordinates =
            $"{FormatLongitude(query.From.Longitude)},{FormatLatitude(query.From.Latitude)};" +
            $"{FormatLongitude(query.To.Longitude)},{FormatLatitude(query.To.Latitude)}";
        return new Uri(
            $"{baseUrl}/route/v1/{profile}/{coordinates}" +
            "?overview=full&geometries=geojson&steps=true&alternatives=false",
            UriKind.Absolute);
    }

    private static string FormatLongitude(double longitude) =>
        longitude.ToString("R", CultureInfo.InvariantCulture);

    private static string FormatLatitude(double latitude) =>
        latitude.ToString("R", CultureInfo.InvariantCulture);

    private static RouteResponse? Map(OsrmRouteResponse? payload, RoutingQuery query)
    {
        if (payload is null || string.IsNullOrWhiteSpace(payload.Code))
        {
            throw InvalidResponse("Пустой ответ OSRM.");
        }

        if (string.Equals(payload.Code, "NoRoute", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(payload.Code, "NoSegment", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (!string.Equals(payload.Code, "Ok", StringComparison.OrdinalIgnoreCase))
        {
            throw InvalidResponse("OSRM не смог построить маршрут: " + payload.Code + ".");
        }

        var route = payload.Routes?.FirstOrDefault();
        if (route is null)
        {
            return null;
        }

        var geometry = new List<Coordinates>();
        foreach (var coordinate in route.Geometry?.Coordinates ?? [])
        {
            if (TryMapCoordinate(coordinate, out var mapped))
            {
                geometry.Add(mapped);
            }
        }

        if (geometry.Count == 0)
        {
            throw InvalidResponse("OSRM вернул маршрут без геометрии.");
        }

        var steps = (route.Legs ?? [])
            .SelectMany(leg => leg.Steps ?? [])
            .Select(step => new RouteStep
            {
                RoadName = NullIfEmpty(step.Name),
                DistanceMeters = Math.Round(step.Distance, 1, MidpointRounding.AwayFromZero),
                DurationSeconds = Math.Round(step.Duration, 1, MidpointRounding.AwayFromZero),
                ManeuverType = NullIfEmpty(step.Maneuver?.Type),
                ManeuverModifier = NullIfEmpty(step.Maneuver?.Modifier),
            })
            .ToList();

        var snappedFrom = TryGetWaypoint(payload.Waypoints, 0) ?? query.From;
        var snappedTo = TryGetWaypoint(payload.Waypoints, 1) ?? query.To;

        return new RouteResponse
        {
            Profile = query.Profile,
            Provider = ProviderName,
            From = query.From,
            To = query.To,
            SnappedFrom = snappedFrom,
            SnappedTo = snappedTo,
            DistanceMeters = Math.Round(route.Distance, 1, MidpointRounding.AwayFromZero),
            DurationSeconds = Math.Round(route.Duration, 1, MidpointRounding.AwayFromZero),
            Geometry = geometry,
            Steps = steps,
        };
    }

    private static Coordinates? TryGetWaypoint(List<OsrmWaypoint>? waypoints, int index)
    {
        if (waypoints is null || index >= waypoints.Count)
        {
            return null;
        }

        return TryMapCoordinate(waypoints[index].Location, out var coordinates)
            ? coordinates
            : null;
    }

    private static bool TryMapCoordinate(
        double[]? coordinate,
        out Coordinates coordinates)
    {
        coordinates = default!;
        if (coordinate is not { Length: >= 2 } ||
            !double.IsFinite(coordinate[0]) ||
            !double.IsFinite(coordinate[1]) ||
            coordinate[0] is < -180 or > 180 ||
            coordinate[1] is < -90 or > 90)
        {
            return false;
        }

        coordinates = new Coordinates
        {
            Longitude = coordinate[0],
            Latitude = coordinate[1],
        };
        return true;
    }

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static ApiException InvalidResponse(string detail) =>
        new(
            StatusCodes.Status502BadGateway,
            "ROUTING_PROVIDER_ERROR",
            "Ошибка маршрутизатора",
            detail);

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

    private sealed class OsrmRouteResponse
    {
        [JsonPropertyName("code")]
        public string? Code { get; set; }

        [JsonPropertyName("message")]
        public string? Message { get; set; }

        [JsonPropertyName("routes")]
        public List<OsrmRoute>? Routes { get; set; }

        [JsonPropertyName("waypoints")]
        public List<OsrmWaypoint>? Waypoints { get; set; }
    }

    private sealed class OsrmRoute
    {
        [JsonPropertyName("distance")]
        public double Distance { get; set; }

        [JsonPropertyName("duration")]
        public double Duration { get; set; }

        [JsonPropertyName("geometry")]
        public OsrmGeometry? Geometry { get; set; }

        [JsonPropertyName("legs")]
        public List<OsrmLeg>? Legs { get; set; }
    }

    private sealed class OsrmGeometry
    {
        [JsonPropertyName("coordinates")]
        public List<double[]>? Coordinates { get; set; }
    }

    private sealed class OsrmLeg
    {
        [JsonPropertyName("steps")]
        public List<OsrmStep>? Steps { get; set; }
    }

    private sealed class OsrmStep
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("distance")]
        public double Distance { get; set; }

        [JsonPropertyName("duration")]
        public double Duration { get; set; }

        [JsonPropertyName("maneuver")]
        public OsrmManeuver? Maneuver { get; set; }
    }

    private sealed class OsrmManeuver
    {
        [JsonPropertyName("type")]
        public string? Type { get; set; }

        [JsonPropertyName("modifier")]
        public string? Modifier { get; set; }
    }

    private sealed class OsrmWaypoint
    {
        [JsonPropertyName("location")]
        public double[]? Location { get; set; }
    }
}
