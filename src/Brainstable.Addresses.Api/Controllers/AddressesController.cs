using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Errors;
using Brainstable.Addresses.Geocoding;
using Brainstable.Addresses.Normalization;
using Microsoft.AspNetCore.Mvc;

namespace Brainstable.Addresses.Controllers;

/// <summary>Нормализация и геокодирование российских адресов.</summary>
[ApiController]
[Route("api/v1/addresses")]
[Produces("application/json")]
public sealed class AddressesController(
    IAddressNormalizer normalizer,
    IGeocodingService geocoding) : ControllerBase
{
    /// <summary>Нормализует адрес, переданный в теле запроса.</summary>
    [HttpPost("normalize")]
    [ProducesResponseType<NormalizeAddressResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public ActionResult<NormalizeAddressResponse> Normalize([FromBody] AddressRequest request) =>
        Ok(normalizer.Normalize(request.Address!));

    /// <summary>Нормализует адрес, переданный в строке запроса.</summary>
    [HttpGet("normalize")]
    [ProducesResponseType<NormalizeAddressResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public ActionResult<NormalizeAddressResponse> NormalizeFromQuery([FromQuery] string? address)
    {
        var validationProblem = ValidateQueryAddress(address);
        return validationProblem is not null
            ? validationProblem.ToProblemResult()
            : Ok(normalizer.Normalize(address!));
    }

    /// <summary>Находит координаты по адресу, переданному в теле запроса.</summary>
    [HttpPost("geocode")]
    [ProducesResponseType<GeocodeAddressResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GeocodeAddressResponse>> Geocode(
        [FromBody] GeocodeAddressRequest request,
        CancellationToken cancellationToken)
    {
        var response = await geocoding.GeocodeAsync(
            request.Address!,
            request.MinPrecision,
            cancellationToken);
        return Ok(response);
    }

    /// <summary>Находит координаты по адресу, переданному в строке запроса.</summary>
    [HttpGet("geocode")]
    [ProducesResponseType<GeocodeAddressResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GeocodeAddressResponse>> GeocodeFromQuery(
        [FromQuery] string? address,
        [FromQuery] GeocodePrecision? minPrecision,
        CancellationToken cancellationToken)
    {
        var validationProblem = ValidateQueryAddress(address);
        if (validationProblem is not null)
        {
            return validationProblem.ToProblemResult();
        }

        var response = await geocoding.GeocodeAsync(address!, minPrecision, cancellationToken);
        return Ok(response);
    }

    private ProblemDetails? ValidateQueryAddress(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            return ApiProblems.Validation(HttpContext, new Dictionary<string, string[]>
            {
                ["address"] = ["Укажите адрес."],
            });
        }

        if (address.Length > AddressLimits.MaxLength)
        {
            return ApiProblems.Validation(HttpContext, new Dictionary<string, string[]>
            {
                ["address"] = [$"Адрес должен содержать не более {AddressLimits.MaxLength} символов."],
            });
        }

        return null;
    }
}
