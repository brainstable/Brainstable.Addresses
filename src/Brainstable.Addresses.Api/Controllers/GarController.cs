using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Errors;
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

    /// <summary>Возвращает подсказки по частичному адресу из ГАР.</summary>
    [HttpGet("gar/hints")]
    [ProducesResponseType<GarHintsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GarHintsResponse>> GetHints(
        [FromQuery] string? query,
        CancellationToken cancellationToken)
    {
        var validationProblem = ValidateText(
            query,
            "query",
            "Укажите часть адреса для подсказки.",
            AddressLimits.MaxLength,
            $"Запрос должен содержать не более {AddressLimits.MaxLength} символов.");
        if (validationProblem is not null)
        {
            return validationProblem.ToProblemResult();
        }

        return Ok(await fias.GetHintsAsync(query!, cancellationToken));
    }

    /// <summary>Возвращает ограниченный список объектов ГАР по пути или части названия.</summary>
    [HttpPost("gar/items")]
    [ProducesResponseType<GarItemsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GarItemsResponse>> GetItems(
        [FromBody] GarItemsRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Path) && string.IsNullOrWhiteSpace(request.NamePart))
        {
            return ApiProblems.Validation(HttpContext, new Dictionary<string, string[]>
            {
                ["path"] = ["Укажите path или namePart для поиска объектов ГАР."],
                ["namePart"] = ["Укажите path или namePart для поиска объектов ГАР."],
            }).ToProblemResult();
        }

        return Ok(await fias.GetItemsAsync(request, cancellationToken));
    }

    /// <summary>Находит объекты ГАР по кадастровому номеру.</summary>
    [HttpGet("gar/objects/by-cadastral-number")]
    [ProducesResponseType<GarCadastralLookupResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GarCadastralLookupResponse>> GetByCadastralNumber(
        [FromQuery] string? cadastralNumber,
        CancellationToken cancellationToken)
    {
        var validationProblem = ValidateText(
            cadastralNumber,
            "cadastralNumber",
            "Укажите кадастровый номер.",
            64,
            "Кадастровый номер должен содержать не более 64 символов.");
        if (validationProblem is not null)
        {
            return validationProblem.ToProblemResult();
        }

        return Ok(await fias.GetByCadastralNumberAsync(cadastralNumber!, cancellationToken));
    }

    /// <summary>Проверяет, является ли один объект ГАР потомком другого в иерархии.</summary>
    [HttpGet("gar/hierarchy/is-descendant")]
    [ProducesResponseType<GarDescendantCheckResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GarDescendantCheckResponse>> IsDescendant(
        [FromQuery] long ancestorId,
        [FromQuery] long descendantId,
        CancellationToken cancellationToken)
    {
        if (ancestorId <= 0 || descendantId <= 0)
        {
            return InvalidObjectIds(nameof(ancestorId), nameof(descendantId));
        }

        return Ok(await fias.IsDescendantAsync(ancestorId, descendantId, cancellationToken));
    }

    /// <summary>Проверяет, есть ли у объекта ГАР дочерние объекты до указанного уровня.</summary>
    [HttpGet("gar/hierarchy/has-descendants")]
    [ProducesResponseType<GarHasDescendantsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GarHasDescendantsResponse>> HasDescendants(
        [FromQuery] long parentId,
        CancellationToken cancellationToken,
        [FromQuery] int upToLevel = 10)
    {
        if (parentId <= 0)
        {
            return InvalidObjectIds(nameof(parentId), null);
        }

        if (upToLevel is < 1 or > 17)
        {
            return ApiProblems.Validation(HttpContext, new Dictionary<string, string[]>
            {
                ["upToLevel"] = ["Уровень должен быть от 1 до 17."],
            }).ToProblemResult();
        }

        return Ok(await fias.HasDescendantsAsync(parentId, upToLevel, cancellationToken));
    }

    private ProblemDetails? ValidateText(
        string? value,
        string field,
        string emptyMessage,
        int maxLength,
        string tooLongMessage)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return ApiProblems.Validation(HttpContext, new Dictionary<string, string[]>
            {
                [field] = [emptyMessage],
            });
        }

        if (value.Length > maxLength)
        {
            return ApiProblems.Validation(HttpContext, new Dictionary<string, string[]>
            {
                [field] = [tooLongMessage],
            });
        }

        return null;
    }

    private ActionResult InvalidObjectIds(string firstField, string? secondField)
    {
        var errors = new Dictionary<string, string[]>
        {
            [firstField] = ["Идентификатор объекта ГАР должен быть положительным числом."],
        };
        if (secondField is not null)
        {
            errors[secondField] = ["Идентификатор объекта ГАР должен быть положительным числом."];
        }

        return ApiProblems.Validation(HttpContext, errors).ToProblemResult();
    }
}
