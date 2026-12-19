using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Brainstable.Addresses.Errors;

/// <summary>Преобразует исключения конвейера в единообразные ответы Problem Details.</summary>
public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            return true;
        }

        ProblemDetails problem;
        if (exception is ApiException apiException)
        {
            problem = ApiProblems.Create(
                httpContext,
                apiException.StatusCode,
                apiException.Code,
                apiException.Title,
                apiException.Message);

            if (apiException.RetryAfter is { } retryAfter)
            {
                httpContext.Response.Headers.RetryAfter =
                    Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
                problem.Extensions["retryAfterSeconds"] =
                    Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
            }
        }
        else
        {
            logger.LogError(exception, "Необработанное исключение при обработке запроса {Method} {Path}.",
                httpContext.Request.Method, httpContext.Request.Path);

            problem = ApiProblems.Create(
                httpContext,
                StatusCodes.Status500InternalServerError,
                "INTERNAL_ERROR",
                "Внутренняя ошибка сервера",
                "Не удалось обработать запрос. Повторите попытку позже.");
        }

        httpContext.Response.StatusCode = problem.Status!.Value;
        await httpContext.Response.WriteAsJsonAsync(
            problem,
            options: null,
            contentType: ApiProblems.ContentType,
            cancellationToken: cancellationToken);

        return true;
    }
}
