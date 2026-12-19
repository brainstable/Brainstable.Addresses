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
