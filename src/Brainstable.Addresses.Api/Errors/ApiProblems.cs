using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace Brainstable.Addresses.Errors;

/// <summary>Фабрика ответов в формате Problem Details (RFC 9457).</summary>
public static class ApiProblems
{
    public const string ContentType = "application/problem+json";

    private static readonly JsonSerializerOptions ProblemJsonOptions = new(JsonSerializerDefaults.Web);

    public static ProblemDetails Create(
        HttpContext context,
        int status,
        string code,
        string title,
        string detail)
    {
        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path,
        };

        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = GetTraceId(context);
        return problem;
    }

    public static ValidationProblemDetails Validation(
        HttpContext context,
        IDictionary<string, string[]> errors)
    {
        var problem = new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Ошибка валидации запроса",
            Detail = "Проверьте правильность заполнения полей запроса.",
            Instance = context.Request.Path,
        };

        problem.Extensions["code"] = "VALIDATION_ERROR";
        problem.Extensions["traceId"] = GetTraceId(context);
        return problem;
    }

    public static ContentResult ToProblemResult(this ProblemDetails problem)
    {
        var status = problem.Status ?? StatusCodes.Status500InternalServerError;
        var payload = JsonSerializer.Serialize(problem, problem.GetType(), ProblemJsonOptions);

        return new ContentResult
        {
            Content = payload,
            ContentType = $"{ContentType}; charset=utf-8",
            StatusCode = status,
        };
    }

    private static string GetTraceId(HttpContext context) =>
        Activity.Current?.Id ?? context.TraceIdentifier;
}
