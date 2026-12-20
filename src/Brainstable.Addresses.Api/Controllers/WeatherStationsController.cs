using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Errors;
using Brainstable.Addresses.WeatherStations;
using Microsoft.AspNetCore.Mvc;

namespace Brainstable.Addresses.Controllers;

/// <summary>Поиск метеостанций по пятизначному номеру WMO/SYNOP.</summary>
[ApiController]
[Route("api/v1/weather-stations")]
[Produces("application/json")]
public sealed class WeatherStationsController(IWeatherStationCatalog stations) : ControllerBase
{
    /// <summary>Возвращает метаданные метеостанции по WMO ID.</summary>
    [HttpGet("{wmoId}")]
    [ProducesResponseType<WeatherStationLookupResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<WeatherStationLookupResponse>> Lookup(
        string wmoId,
        CancellationToken cancellationToken)
    {
        var normalized = wmoId.Trim();
        if (normalized.Length != 5 || !normalized.All(char.IsAsciiDigit))
        {
            return ApiProblems.Validation(HttpContext, new Dictionary<string, string[]>
            {
                ["wmoId"] = ["WMO ID метеостанции должен состоять из пяти цифр."],
            }).ToProblemResult();
        }

        var response = await stations.LookupByWmoIdAsync(normalized, cancellationToken);
        if (response.Stations.Count == 0)
        {
            throw new ApiException(
                StatusCodes.Status404NotFound,
                "WEATHER_STATION_NOT_FOUND",
                "Метеостанция не найдена",
                $"В справочнике метеостанций нет записи с WMO ID {normalized}.");
        }

        return Ok(response);
    }

    /// <summary>Возвращает состав встроенного справочника метеостанций.</summary>
    [HttpGet("status")]
    [ProducesResponseType<WeatherStationStatusResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<WeatherStationStatusResponse>> GetStatus(
        CancellationToken cancellationToken) =>
        Ok(await stations.GetStatusAsync(cancellationToken));
}
