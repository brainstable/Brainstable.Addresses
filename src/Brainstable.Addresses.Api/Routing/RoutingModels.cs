using Brainstable.Addresses.Contracts;

namespace Brainstable.Addresses.Routing;

/// <summary>Запрос к провайдеру маршрутизации.</summary>
public sealed record RoutingQuery
{
    public required Coordinates From { get; init; }

    public required Coordinates To { get; init; }

    public required string Profile { get; init; }
}

/// <summary>Провайдер расчёта маршрута между двумя точками.</summary>
public interface IRoutingProvider
{
    /// <summary>Возвращает маршрут или null, если провайдер не нашёл путь между точками.</summary>
    Task<RouteResponse?> RouteAsync(RoutingQuery query, CancellationToken cancellationToken);
}
