using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Errors;
using Brainstable.Addresses.Routing;
using Microsoft.AspNetCore.Mvc;

namespace Brainstable.Addresses.Controllers;

/// <summary>Расчёт маршрута между двумя точками по данным OpenStreetMap через OSRM.</summary>
[ApiController]
[Route("api/v1/routes")]
[Produces("application/json")]
public sealed class RoutesController(IRoutingService routing) : ControllerBase
{
    /// <summary>Строит маршрут по координатам, переданным в строке запроса.</summary>
    [HttpGet]
    [ProducesResponseType<RouteResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<RouteResponse>> RouteFromQuery(
        [FromQuery] double? fromLatitude,
        [FromQuery] double? fromLongitude,
        [FromQuery] double? toLatitude,
        [FromQuery] double? toLongitude,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        ValidateCoordinate(
            errors,
            fromLatitude,
            "fromLatitude",
            "широту начальной точки",
            -90,
            90);
        ValidateCoordinate(
            errors,
            fromLongitude,
            "fromLongitude",
            "долготу начальной точки",
            -180,
            180);
        ValidateCoordinate(
            errors,
            toLatitude,
            "toLatitude",
            "широту конечной точки",
            -90,
            90);
        ValidateCoordinate(
            errors,
            toLongitude,
            "toLongitude",
            "долготу конечной точки",
            -180,
            180);
        if (errors.Count > 0)
        {
            return ApiProblems.Validation(HttpContext, errors).ToProblemResult();
        }

        var response = await routing.BuildRouteAsync(
            new Coordinates
            {
                Latitude = fromLatitude!.Value,
                Longitude = fromLongitude!.Value,
            },
            new Coordinates
            {
                Latitude = toLatitude!.Value,
                Longitude = toLongitude!.Value,
            },
            cancellationToken);
        return Ok(response);
    }

    /// <summary>Строит маршрут по двум точкам в JSON-теле запроса.</summary>
    [HttpPost]
    [ProducesResponseType<RouteResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<RouteResponse>> Route(
        [FromBody] RouteRequest request,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        ValidatePoint(errors, request.From, "from", "начальной точки");
        ValidatePoint(errors, request.To, "to", "конечной точки");
        if (errors.Count > 0)
        {
            return ApiProblems.Validation(HttpContext, errors).ToProblemResult();
        }

        return Ok(await routing.BuildRouteAsync(
            request.From!,
            request.To!,
            cancellationToken));
    }

    private static void ValidatePoint(
        IDictionary<string, string[]> errors,
        Coordinates? point,
        string keyPrefix,
        string label)
    {
        if (point is null)
        {
            errors[keyPrefix] = [$"Укажите координаты {label}."];
            return;
        }

        if (!double.IsFinite(point.Latitude) || point.Latitude is < -90 or > 90)
        {
            errors[$"{keyPrefix}.latitude"] =
                [$"Широта {label} должна быть числом от −90 до 90."];
        }

        if (!double.IsFinite(point.Longitude) || point.Longitude is < -180 or > 180)
        {
            errors[$"{keyPrefix}.longitude"] =
                [$"Долгота {label} должна быть числом от −180 до 180."];
        }
    }

    private static void ValidateCoordinate(
        IDictionary<string, string[]> errors,
        double? value,
        string key,
        string label,
        double minimum,
        double maximum)
    {
        if (value is null)
        {
            errors[key] = [$"Укажите {label}."];
            return;
        }

        if (!double.IsFinite(value.Value) || value < minimum || value > maximum)
        {
            errors[key] =
                [$"Значение должно быть числом от {minimum} до {maximum}: {label}."];
        }
    }
}
