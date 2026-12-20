using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Errors;
using Microsoft.Extensions.Options;

namespace Brainstable.Addresses.Routing;

/// <summary>Проверяет координаты и получает маршрут у выбранного провайдера.</summary>
public interface IRoutingService
{
    Task<RouteResponse> BuildRouteAsync(
        Coordinates from,
        Coordinates to,
        CancellationToken cancellationToken);
}

public sealed class RoutingService(
    IRoutingProvider provider,
    IOptions<RoutingOptions> options) : IRoutingService
{
    public async Task<RouteResponse> BuildRouteAsync(
        Coordinates from,
        Coordinates to,
        CancellationToken cancellationToken)
    {
        ValidateCoordinates(from, "начальной точки");
        ValidateCoordinates(to, "конечной точки");

        var result = await provider.RouteAsync(
            new RoutingQuery
            {
                From = from,
                To = to,
                Profile = options.Value.Profile,
            },
            cancellationToken);

        if (result is null)
        {
            throw new ApiException(
                StatusCodes.Status404NotFound,
                "ROUTING_NOT_FOUND",
                "Маршрут не найден",
                "Маршрутизатор не смог построить путь между указанными точками. Проверьте координаты и доступность дорог.");
        }

        return result;
    }

    private static void ValidateCoordinates(Coordinates coordinates, string label)
    {
        if (!double.IsFinite(coordinates.Latitude) ||
            !double.IsFinite(coordinates.Longitude) ||
            coordinates.Latitude is < -90 or > 90 ||
            coordinates.Longitude is < -180 or > 180)
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "INVALID_ROUTE_COORDINATES",
                "Некорректные координаты маршрута",
                $"Координаты {label} должны быть в диапазонах: широта от −90 до 90, долгота от −180 до 180.");
        }
    }
}
