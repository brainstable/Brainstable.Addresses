using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Errors;
using Brainstable.Addresses.GarIndex;
using Microsoft.AspNetCore.Mvc;

namespace Brainstable.Addresses.Controllers;

/// <summary>Локальный индекс наблюдаемых объектов ГАР и журнал изменений.</summary>
[ApiController]
[Route("api/v1/gar/index")]
[Produces("application/json")]
public sealed class GarIndexController(IGarLocalIndex index) : ControllerBase
{
    /// <summary>Возвращает состояние локального индекса.</summary>
    [HttpGet("status")]
    [ProducesResponseType<GarIndexStatusResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GarIndexStatusResponse>> GetStatus(CancellationToken cancellationToken) =>
        Ok(await index.GetStatusAsync(cancellationToken));

    /// <summary>Возвращает ранее проиндексированный объект ГАР без обращения к внешнему API.</summary>
    [HttpGet("objects/{objectGuid:guid}")]
    [ProducesResponseType<GarAddressObject>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GarAddressObject>> GetObject(
        Guid objectGuid,
        CancellationToken cancellationToken)
    {
        var garObject = await index.GetObjectAsync(objectGuid, cancellationToken);
        if (garObject is null)
        {
            throw new ApiException(
                StatusCodes.Status404NotFound,
                "GAR_INDEX_OBJECT_NOT_FOUND",
                "Объект отсутствует в локальном индексе",
                "В локальном индексе ГАР нет объекта с указанным GUID. " +
                "Проверьте объект через официальный API ФИАС.");
        }

        return Ok(garObject);
    }

    /// <summary>Возвращает последние изменения локального индекса.</summary>
    [HttpGet("changes")]
    [ProducesResponseType<GarIndexChangesResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GarIndexChangesResponse>> GetChanges(
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 200)
        {
            return ApiProblems.Validation(HttpContext, new Dictionary<string, string[]>
            {
                ["limit"] = ["Количество записей должно быть от 1 до 200."],
            }).ToProblemResult();
        }

        return Ok(await index.GetChangesAsync(limit, cancellationToken));
    }

    /// <summary>Проверяет проиндексированные объекты по официальному API и фиксирует изменения.</summary>
    [HttpPost("refresh")]
    [ProducesResponseType<GarIndexRefreshResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GarIndexRefreshResponse>> Refresh(CancellationToken cancellationToken) =>
        Ok(await index.RefreshAsync(cancellationToken));
}
