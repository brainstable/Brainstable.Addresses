using System.ComponentModel.DataAnnotations;

namespace Brainstable.Addresses.Contracts;

/// <summary>Запрос маршрута между двумя точками.</summary>
public sealed record RouteRequest
{
    /// <summary>Начальная точка.</summary>
    [Required(ErrorMessage = "Укажите начальную точку.")]
    public Coordinates? From { get; init; }

    /// <summary>Конечная точка.</summary>
    [Required(ErrorMessage = "Укажите конечную точку.")]
    public Coordinates? To { get; init; }
}

/// <summary>Шаг маршрута OSRM.</summary>
public sealed record RouteStep
{
    public string? RoadName { get; init; }

    public required double DistanceMeters { get; init; }

    public required double DurationSeconds { get; init; }

    public string? ManeuverType { get; init; }

    public string? ManeuverModifier { get; init; }
}

/// <summary>Результат расчёта маршрута по данным OSRM.</summary>
public sealed record RouteResponse
{
    /// <summary>Профиль OSRM, для которого построен маршрут.</summary>
    public required string Profile { get; init; }

    /// <summary>Идентификатор провайдера, сейчас «osrm».</summary>
    public required string Provider { get; init; }

    /// <summary>Запрошенная начальная точка.</summary>
    public required Coordinates From { get; init; }

    /// <summary>Запрошенная конечная точка.</summary>
    public required Coordinates To { get; init; }

    /// <summary>Начальная точка, привязанная OSRM к дороге.</summary>
    public required Coordinates SnappedFrom { get; init; }

    /// <summary>Конечная точка, привязанная OSRM к дороге.</summary>
    public required Coordinates SnappedTo { get; init; }

    /// <summary>Длина маршрута в метрах.</summary>
    public required double DistanceMeters { get; init; }

    /// <summary>Расчётное время в пути в секундах.</summary>
    public required double DurationSeconds { get; init; }

    /// <summary>Точки линии маршрута в порядке движения.</summary>
    public required IReadOnlyList<Coordinates> Geometry { get; init; }

    /// <summary>Шаги маршрута с дорогами и манёврами.</summary>
    public required IReadOnlyList<RouteStep> Steps { get; init; }
}
