using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Errors;
using Brainstable.Addresses.Normalization;

namespace Brainstable.Addresses.Geocoding;

/// <summary>Оркестрирует нормализацию адреса, обращение к геокодеру и проверку точности.</summary>
public interface IGeocodingService
{
    Task<GeocodeAddressResponse> GeocodeAsync(
        string address,
        GeocodePrecision? minPrecision,
        CancellationToken cancellationToken);

    Task<ReverseGeocodeResponse> ReverseGeocodeAsync(
        double latitude,
        double longitude,
        CancellationToken cancellationToken);
}

public sealed class GeocodingService(
    IAddressNormalizer normalizer,
    IGeocodingProvider provider) : IGeocodingService
{
    public async Task<GeocodeAddressResponse> GeocodeAsync(
        string address,
        GeocodePrecision? minPrecision,
        CancellationToken cancellationToken)
    {
        if (minPrecision is { } requiredPrecision && !Enum.IsDefined(requiredPrecision))
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "INVALID_MIN_PRECISION",
                "Некорректная минимальная точность",
                "Допустимые значения minPrecision: unknown, country, region, district, locality, street, house.");
        }

        var normalized = normalizer.Normalize(address);
        var result = await provider.GeocodeAsync(
            new GeocodingQuery
            {
                NormalizedAddress = normalized.NormalizedAddress,
                Components = normalized.Components,
            },
            cancellationToken);

        if (result is null)
        {
            throw new ApiException(
                StatusCodes.Status404NotFound,
                "GEOCODING_NOT_FOUND",
                "Адрес не найден",
                "Геокодер не смог найти объект по указанному адресу. Уточните адрес.");
        }

        if (minPrecision is { } minimum &&
            minimum != GeocodePrecision.Unknown &&
            result.Precision < minimum)
        {
            throw new ApiException(
                StatusCodes.Status422UnprocessableEntity,
                "GEOCODING_PRECISION_TOO_LOW",
                "Недостаточная точность геокодирования",
                $"Найден объект с точностью «{DescribePrecision(result.Precision)}», " +
                $"но требуется не ниже «{DescribePrecision(minimum)}». Уточните адрес (например, добавьте номер дома).");
        }

        return new GeocodeAddressResponse
        {
            OriginalAddress = normalized.OriginalAddress,
            NormalizedAddress = normalized.NormalizedAddress,
            Components = normalized.Components,
            Warnings = normalized.Warnings,
            Coordinates = new Coordinates
            {
                Latitude = result.Latitude,
                Longitude = result.Longitude,
            },
            Precision = result.Precision,
            Provider = result.Provider,
            ProviderPlaceId = result.ProviderPlaceId,
            MatchedAddress = result.MatchedAddress,
        };
    }

    public async Task<ReverseGeocodeResponse> ReverseGeocodeAsync(
        double latitude,
        double longitude,
        CancellationToken cancellationToken)
    {
        if (!double.IsFinite(latitude) ||
            !double.IsFinite(longitude) ||
            latitude is < -90 or > 90 ||
            longitude is < -180 or > 180)
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "INVALID_COORDINATES",
                "Некорректные координаты",
                "Широта должна быть числом от −90 до 90, долгота — от −180 до 180.");
        }

        var result = await provider.ReverseGeocodeAsync(
            new ReverseGeocodingQuery
            {
                Latitude = latitude,
                Longitude = longitude,
            },
            cancellationToken);

        if (result is null)
        {
            throw new ApiException(
                StatusCodes.Status404NotFound,
                "REVERSE_GEOCODING_NOT_FOUND",
                "Адрес не найден",
                "Геокодер не смог определить адрес по указанным координатам. Проверьте координаты.");
        }

        var sourceText = string.IsNullOrWhiteSpace(result.AddressText)
            ? result.MatchedAddress
            : result.AddressText;
        NormalizeAddressResponse normalized;
        try
        {
            normalized = normalizer.Normalize(sourceText);
        }
        catch (ApiException exception) when (
            exception.StatusCode is StatusCodes.Status400BadRequest or
            StatusCodes.Status422UnprocessableEntity)
        {
            throw new ApiException(
                StatusCodes.Status422UnprocessableEntity,
                "REVERSE_GEOCODING_NOT_NORMALIZED",
                "Не удалось разобрать адрес",
                "Геокодер вернул адрес, который не удалось нормализовать. Уточните координаты.",
                innerException: exception);
        }

        return new ReverseGeocodeResponse
        {
            QueryCoordinates = new Coordinates
            {
                Latitude = latitude,
                Longitude = longitude,
            },
            Coordinates = new Coordinates
            {
                Latitude = result.Latitude,
                Longitude = result.Longitude,
            },
            Precision = result.Precision,
            Provider = result.Provider,
            ProviderPlaceId = result.ProviderPlaceId,
            MatchedAddress = result.MatchedAddress,
            NormalizedAddress = normalized.NormalizedAddress,
            Components = normalized.Components,
            Warnings = normalized.Warnings,
            DistanceMeters = Math.Round(
                CalculateDistanceMeters(latitude, longitude, result.Latitude, result.Longitude),
                1,
                MidpointRounding.AwayFromZero),
        };
    }

    private static double CalculateDistanceMeters(
        double latitude1,
        double longitude1,
        double latitude2,
        double longitude2)
    {
        const double EarthRadiusMeters = 6_371_000;
        var latitudeDelta = DegreesToRadians(latitude2 - latitude1);
        var longitudeDelta = DegreesToRadians(longitude2 - longitude1);
        var firstLatitude = DegreesToRadians(latitude1);
        var secondLatitude = DegreesToRadians(latitude2);
        var a = Math.Pow(Math.Sin(latitudeDelta / 2), 2) +
                Math.Cos(firstLatitude) * Math.Cos(secondLatitude) *
                Math.Pow(Math.Sin(longitudeDelta / 2), 2);
        return 2 * EarthRadiusMeters * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }

    private static double DegreesToRadians(double degrees) => degrees * Math.PI / 180;

    private static string DescribePrecision(GeocodePrecision precision) => precision switch
    {
        GeocodePrecision.Country => "страна",
        GeocodePrecision.Region => "регион",
        GeocodePrecision.District => "район",
        GeocodePrecision.Locality => "населённый пункт",
        GeocodePrecision.Street => "улица",
        GeocodePrecision.House => "дом",
        _ => "неизвестно",
    };
}
