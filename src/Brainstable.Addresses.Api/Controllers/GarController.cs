using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Fias;
using Microsoft.AspNetCore.Mvc;

namespace Brainstable.Addresses.Controllers;

/// <summary>Проверка адресов по Государственному адресному реестру через официальный API ФИАС.</summary>
[ApiController]
[Route("api/v1")]
[Produces("application/json")]
public sealed class GarController(IFiasAddressService fias) : ControllerBase
{
    /// <summary>Сопоставляет адрес с объектом ГАР и возвращает GUID.</summary>
    [HttpPost("addresses/gar/match")]
    [ProducesResponseType<GarMatchResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GarMatchResponse>> Match(
        [FromBody] GarMatchRequest request,
        CancellationToken cancellationToken)
    {
        var response = await fias.MatchAsync(
            request.Address!,
            request.IncludeInactive,
            cancellationToken);
        return Ok(response);
    }

    /// <summary>Возвращает объект ГАР по его GUID.</summary>
    [HttpGet("gar/objects/{objectGuid:guid}")]
    [ProducesResponseType<GarAddressObject>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GarAddressObject>> GetByGuid(
        Guid objectGuid,
        CancellationToken cancellationToken) =>
        Ok(await fias.GetByGuidAsync(objectGuid, cancellationToken));
}
