namespace Brainstable.Addresses.Geocoding;

/// <summary>Параметры взаимодействия с Nominatim.</summary>
public sealed class GeocodingOptions
{
    public const string SectionName = "Geocoding";

    /// <summary>Базовый адрес Nominatim. Можно указать собственный экземпляр.</summary>
    public string BaseUrl { get; set; } = "https://nominatim.openstreetmap.org/";

    /// <summary>User-Agent, идентифицирующий приложение в запросах к Nominatim.</summary>
    public string UserAgent { get; set; } = "Brainstable.Addresses/1.0";

    /// <summary>Контактный email для публичного Nominatim (передаётся в User-Agent и параметре email).</summary>
    public string? ContactEmail { get; set; }

    /// <summary>Язык предпочтительных названий в ответе Nominatim.</summary>
    public string Language { get; set; } = "ru";

    /// <summary>Коды стран через запятую. Для пустой строки ограничение по стране отключается.</summary>
    public string CountryCodes { get; set; } = "ru";

    /// <summary>Таймаут одного запроса к геокодеру в секундах.</summary>
    public int TimeoutSeconds { get; set; } = 10;

    /// <summary>Минимальный интервал между запросами к геокодеру в миллисекундах.</summary>
    public int MinRequestIntervalMilliseconds { get; set; } = 1100;

    /// <summary>Время жизни кэша успешных результатов в минутах. 0 — не кэшировать.</summary>
    public int CacheTtlMinutes { get; set; } = 1440;
}
