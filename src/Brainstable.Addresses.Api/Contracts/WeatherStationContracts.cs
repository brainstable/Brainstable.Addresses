namespace Brainstable.Addresses.Contracts;

/// <summary>Метеостанция из объединённого справочника с WMO/SYNOP-идентификатором.</summary>
public sealed record WeatherStation
{
    /// <summary>Пятизначный номер WMO, используемый в заголовках SYNOP.</summary>
    public required string WmoId { get; init; }

    /// <summary>Русское название станции, если оно есть в источнике.</summary>
    public string? NameRu { get; init; }

    /// <summary>Оригинальное (латинское) название станции.</summary>
    public string? NameEn { get; init; }

    public string? CountryRu { get; init; }

    public string? CountryEn { get; init; }

    public required double Latitude { get; init; }

    public required double Longitude { get; init; }

    /// <summary>Высота станции в метрах; null, если в источнике она не указана.</summary>
    public double? ElevationMeters { get; init; }

    /// <summary>URL источника, из которого взята станция.</summary>
    public string? Source { get; init; }
}

/// <summary>Найденные по WMO ID метеостанции.</summary>
public sealed record WeatherStationLookupResponse
{
    public required string WmoId { get; init; }

    public required IReadOnlyList<WeatherStation> Stations { get; init; }
}

/// <summary>Количество станций из определённого источника.</summary>
public sealed record WeatherStationSourceCount
{
    public required string Source { get; init; }

    public required int Count { get; init; }
}

/// <summary>Состояние локального справочника метеостанций.</summary>
public sealed record WeatherStationStatusResponse
{
    public required int StationCount { get; init; }

    public required int WithRussianNameCount { get; init; }

    public required int WithEnglishNameCount { get; init; }

    public required int WithElevationCount { get; init; }

    public required IReadOnlyList<WeatherStationSourceCount> Sources { get; init; }
}
