using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Errors;
using Brainstable.Addresses.Normalization;
using Microsoft.AspNetCore.Mvc;

namespace Brainstable.Addresses.Controllers;

/// <summary>Нормализация и геокодирование российских адресов.</summary>
[ApiController]
[Route("api/v1/addresses")]
[Produces("application/json")]
public sealed class AddressesController(IAddressNormalizer normalizer) : ControllerBase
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
