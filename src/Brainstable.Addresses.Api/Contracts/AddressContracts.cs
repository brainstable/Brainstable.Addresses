using System.ComponentModel.DataAnnotations;

namespace Brainstable.Addresses.Contracts;

public static class AddressLimits
{
    public const int MaxLength = 500;
}

/// <summary>Запрос на нормализацию адреса.</summary>
public sealed record AddressRequest
{
    /// <summary>Адрес в свободной форме. Например: «г. Москва, ул. Тверская, д. 7».</summary>
    [Required(ErrorMessage = "Укажите адрес.")]
    [StringLength(
        AddressLimits.MaxLength,
        MinimumLength = 1,
        ErrorMessage = "Адрес должен содержать от 1 до 500 символов.")]
    public string? Address { get; init; }
}

/// <summary>Структурированные компоненты нормализованного адреса.</summary>
public sealed record AddressComponents
{
    /// <summary>Почтовый индекс из шести цифр.</summary>
    public string? PostalCode { get; init; }

    /// <summary>Страна. Поддерживаются только адреса России, поэтому значение всегда «Россия».</summary>
    public string Country { get; init; } = "Россия";

    /// <summary>Регион вместе с типом: «Московская обл.», «Республика Татарстан», «Краснодарский край».</summary>
    public string? Region { get; init; }

    /// <summary>Район вместе с сокращением: «Одинцовский р-н».</summary>
    public string? District { get; init; }

    /// <summary>Населённый пункт вместе с типом: «г. Москва», «пос. Октябрьский».</summary>
    public string? Locality { get; init; }

    /// <summary>Улица (или другой элемент адресации) вместе с типом: «ул. Тверская», «пр-кт Мира».</summary>
    public string? Street { get; init; }

    /// <summary>Дом вместе с типом: «д. 7».</summary>
    public string? House { get; init; }

    /// <summary>Корпус, строение или литера: «корп. 1», «стр. 2».</summary>
    public string? Building { get; init; }

    /// <summary>Квартира, офис или помещение: «кв. 12», «оф. 5».</summary>
    public string? Apartment { get; init; }

    /// <summary>Нераспознанные части адреса, сохранённые в нормализованной строке без изменений.</summary>
    public IReadOnlyList<string> Unclassified { get; init; } = [];
}

/// <summary>Предупреждение о неоднозначности или неполноте нормализации.</summary>
public sealed record AddressWarning
{
    /// <summary>Стабильный машинно-читаемый код предупреждения.</summary>
    public required string Code { get; init; }

    /// <summary>Пояснение для пользователя.</summary>
    public required string Message { get; init; }
}

/// <summary>Результат нормализации адреса.</summary>
public sealed record NormalizeAddressResponse
{
    /// <summary>Исходный адрес без пробелов по краям.</summary>
    public required string OriginalAddress { get; init; }

    /// <summary>Каноническая запись адреса.</summary>
    public required string NormalizedAddress { get; init; }

    /// <summary>Структурированные компоненты адреса.</summary>
    public required AddressComponents Components { get; init; }

    /// <summary>Предупреждения о сделанных допущениях и нераспознанных частях.</summary>
    public required IReadOnlyList<AddressWarning> Warnings { get; init; }
}

/// <summary>Географические координаты в системе WGS 84.</summary>
public sealed record Coordinates
{
    /// <summary>Широта в градусах, от −90 до 90.</summary>
    public required double Latitude { get; init; }

    /// <summary>Долгота в градусах, от −180 до 180.</summary>
    public required double Longitude { get; init; }
}

/// <summary>Точность, с которой геокодер сопоставил адрес с объектом.</summary>
public enum GeocodePrecision
{
    Unknown = 0,
    Country = 1,
    Region = 2,
    District = 3,
    Locality = 4,
    Street = 5,
    House = 6,
}

/// <summary>Запрос на геокодирование адреса.</summary>
public sealed record GeocodeAddressRequest
{
    /// <summary>Адрес в свободной форме.</summary>
    [Required(ErrorMessage = "Укажите адрес.")]
    [StringLength(
        AddressLimits.MaxLength,
        MinimumLength = 1,
        ErrorMessage = "Адрес должен содержать от 1 до 500 символов.")]
    public string? Address { get; init; }

    /// <summary>
    /// Минимально допустимая точность результата. Если геокодер нашёл объект менее точно,
    /// возвращается ошибка 422. По умолчанию ограничение отсутствует.
    /// </summary>
    public GeocodePrecision? MinPrecision { get; init; }
}

/// <summary>Результат нормализации и геокодирования адреса.</summary>
public sealed record GeocodeAddressResponse
{
    /// <summary>Исходный адрес без пробелов по краям.</summary>
    public required string OriginalAddress { get; init; }

    /// <summary>Каноническая запись адреса, переданная геокодеру.</summary>
    public required string NormalizedAddress { get; init; }

    /// <summary>Структурированные компоненты адреса.</summary>
    public required AddressComponents Components { get; init; }

    /// <summary>Предупреждения нормализатора.</summary>
    public required IReadOnlyList<AddressWarning> Warnings { get; init; }

    /// <summary>Найденные координаты.</summary>
    public required Coordinates Coordinates { get; init; }

    /// <summary>Точность, с которой адрес сопоставлен с объектом.</summary>
    public required GeocodePrecision Precision { get; init; }

    /// <summary>Идентификатор использованного геокодера, например «nominatim».</summary>
    public required string Provider { get; init; }

    /// <summary>Идентификатор найденного объекта у поставщика геокодирования.</summary>
    public required string ProviderPlaceId { get; init; }

    /// <summary>Адрес объекта в том виде, в каком его вернул геокодер.</summary>
    public required string MatchedAddress { get; init; }
}

/// <summary>Запрос на обратное геокодирование по координатам.</summary>
public sealed record ReverseGeocodeRequest
{
    /// <summary>Широта в градусах, от −90 до 90.</summary>
    [Required(ErrorMessage = "Укажите широту.")]
    [Range(-90d, 90d, ErrorMessage = "Широта должна быть от −90 до 90.")]
    public double? Latitude { get; init; }

    /// <summary>Долгота в градусах, от −180 до 180.</summary>
    [Required(ErrorMessage = "Укажите долготу.")]
    [Range(-180d, 180d, ErrorMessage = "Долгота должна быть от −180 до 180.")]
    public double? Longitude { get; init; }
}

/// <summary>Результат обратного геокодирования: ближайший адрес и его компоненты.</summary>
public sealed record ReverseGeocodeResponse
{
    /// <summary>Координаты, переданные в запросе.</summary>
    public required Coordinates QueryCoordinates { get; init; }

    /// <summary>Координаты найденного объекта, которые вернул геокодер.</summary>
    public required Coordinates Coordinates { get; init; }

    /// <summary>Точность, с которой координаты сопоставлены с адресным объектом.</summary>
    public required GeocodePrecision Precision { get; init; }

    /// <summary>Идентификатор использованного геокодера, например «nominatim».</summary>
    public required string Provider { get; init; }

    /// <summary>Идентификатор найденного объекта у поставщика геокодирования.</summary>
    public required string ProviderPlaceId { get; init; }

    /// <summary>Адрес в том виде, в каком его вернул геокодер.</summary>
    public required string MatchedAddress { get; init; }

    /// <summary>Нормализованный адрес, составленный из структурированных полей ответа геокодера.</summary>
    public required string NormalizedAddress { get; init; }

    /// <summary>Структурированные компоненты адреса.</summary>
    public required AddressComponents Components { get; init; }

    /// <summary>Предупреждения нормализатора.</summary>
    public required IReadOnlyList<AddressWarning> Warnings { get; init; }

    /// <summary>Расстояние от запрошенной точки до найденного объекта в метрах.</summary>
    public double? DistanceMeters { get; init; }
}
