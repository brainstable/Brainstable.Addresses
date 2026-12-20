using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Errors;
using Brainstable.Addresses.Postal;
using Microsoft.AspNetCore.Mvc;

namespace Brainstable.Addresses.Controllers;

/// <summary>Поиск объектов почтовой связи по эталонному справочнику Почты России.</summary>
[ApiController]
[Route("api/v1/postal-codes")]
[Produces("application/json")]
public sealed class PostalCodesController(IPostalReferenceService postal) : ControllerBase
{
    /// <summary>Возвращает объекты почтовой связи и территорию для шестизначного индекса.</summary>
    [HttpGet("{index}")]
    [ProducesResponseType<PostalCodeLookupResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<PostalCodeLookupResponse>> Lookup(
        string index,
        CancellationToken cancellationToken)
    {
        var normalized = index.Trim();
        if (normalized.Length != 6 || !normalized.All(char.IsDigit))
        {
            return ApiProblems.Validation(HttpContext, new Dictionary<string, string[]>
            {
                ["index"] = ["Почтовый индекс должен состоять из шести цифр."],
            }).ToProblemResult();
        }

        var response = await postal.LookupAsync(normalized, cancellationToken);
        if (response.Offices.Count == 0)
        {
            throw new ApiException(
                StatusCodes.Status404NotFound,
                "POSTAL_CODE_NOT_FOUND",
                "Почтовый индекс не найден",
                $"В справочнике Почты России нет объектов для индекса {normalized}.");
        }

        return Ok(response);
    }

    /// <summary>Возвращает состояние локальной копии справочника.</summary>
    [HttpGet("status")]
    [ProducesResponseType<PostalReferenceStatusResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<PostalReferenceStatusResponse>> GetStatus(
        CancellationToken cancellationToken) =>
        Ok(await postal.GetStatusAsync(cancellationToken));

    /// <summary>Загружает или обновляет справочник из Pindx.zip Почты России.</summary>
    [HttpPost("refresh")]
    [ProducesResponseType<PostalReferenceStatusResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<PostalReferenceStatusResponse>> Refresh(
        CancellationToken cancellationToken) =>
        Ok(await postal.RefreshAsync(cancellationToken));
}
