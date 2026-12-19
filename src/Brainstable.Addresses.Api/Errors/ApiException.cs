namespace Brainstable.Addresses.Errors;

/// <summary>Ожидаемая ошибка API, преобразуемая в ответ Problem Details.</summary>
public sealed class ApiException : Exception
{
    public ApiException(
        int statusCode,
        string code,
        string title,
        string detail,
        TimeSpan? retryAfter = null,
        Exception? innerException = null)
        : base(detail, innerException)
    {
        StatusCode = statusCode;
        Code = code;
        Title = title;
        RetryAfter = retryAfter;
    }

    public int StatusCode { get; }

    public string Code { get; }

    public string Title { get; }

    public TimeSpan? RetryAfter { get; }
}
