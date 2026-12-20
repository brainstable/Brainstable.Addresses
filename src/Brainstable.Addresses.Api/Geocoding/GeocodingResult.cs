using Brainstable.Addresses.Contracts;

namespace Brainstable.Addresses.Geocoding;

/// <summary>Нормализованный ответ геокодера, не зависящий от его транспорта.</summary>
public sealed record GeocodingResult
{
    public required double Latitude { get; init; }

    public required double Longitude { get; init; }

    public required GeocodePrecision Precision { get; init; }

    public required string Provider { get; init; }

    public required string ProviderPlaceId { get; init; }

    public required string MatchedAddress { get; init; }

    /// <summary>
    /// Адрес, составленный из структурированных полей ответа геокодера.
    /// Для прямого геокодирования не заполняется; для обратного используется нормализатором.
    /// </summary>
    public string? AddressText { get; init; }
}

/// <summary>Нормализованный адрес и его компоненты, переданные геокодеру.</summary>
public sealed record GeocodingQuery
{
    public required string NormalizedAddress { get; init; }

    public required AddressComponents Components { get; init; }
}

/// <summary>Координаты, по которым нужно определить ближайший адрес.</summary>
public sealed record ReverseGeocodingQuery
{
    public required double Latitude { get; init; }

    public required double Longitude { get; init; }
}

/// <summary>Поставщик геокодирования: адрес ↔ координаты.</summary>
public interface IGeocodingProvider
{
    Task<GeocodingResult?> GeocodeAsync(GeocodingQuery query, CancellationToken cancellationToken);

    Task<GeocodingResult?> ReverseGeocodeAsync(
        ReverseGeocodingQuery query,
        CancellationToken cancellationToken);
}
