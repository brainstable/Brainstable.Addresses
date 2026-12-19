using System.Net;
using System.Text.Json;
using Brainstable.Addresses.Errors;
using Microsoft.Extensions.Options;

namespace Brainstable.Addresses.Fias;

/// <summary>
/// Получает и кэширует публичный master-token ФИАС. Токен запрашивается у сайта ФИАС
/// без регистрации; при HTTP 401 клиент сбрасывает его и повторяет запрос.
/// </summary>
internal sealed class FiasTokenProvider : IFiasTokenProvider, IDisposable
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly FiasOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private string? _token;
    private DateTimeOffset _expiresAt = DateTimeOffset.MinValue;

    public FiasTokenProvider(
        IHttpClientFactory httpClientFactory,
        IOptions<FiasOptions> options,
        TimeProvider timeProvider)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _timeProvider = timeProvider;
    }

    public async Task<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        var token = _token;
        if (token is not null && _timeProvider.GetUtcNow() < _expiresAt)
        {
            return token;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            token = _token;
            if (token is not null && _timeProvider.GetUtcNow() < _expiresAt)
            {
                return token;
            }

            var freshToken = await FetchTokenAsync(cancellationToken);
            _token = freshToken;
            _expiresAt = _timeProvider.GetUtcNow().AddMinutes(_options.TokenLifetimeMinutes);
            return freshToken;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Invalidate()
    {
        _token = null;
        _expiresAt = DateTimeOffset.MinValue;
    }

    private async Task<string> FetchTokenAsync(CancellationToken cancellationToken)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));

        try
        {
            var client = _httpClientFactory.CreateClient(FiasHttpClients.Auth);
            using var response = await client.GetAsync(
                BuildAuthUri(),
                HttpCompletionOption.ResponseHeadersRead,
                timeoutCts.Token);

            if (!response.IsSuccessStatusCode)
            {
                throw new ApiException(
                    StatusCodes.Status502BadGateway,
                    "FIAS_PROVIDER_ERROR",
                    "Ошибка ФИАС",
                    $"Сервис ФИАС вернул HTTP {(int)response.StatusCode} при получении токена.");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: timeoutCts.Token);

            if (!document.RootElement.TryGetProperty("Token", out var tokenElement) ||
                tokenElement.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(tokenElement.GetString()))
            {
                throw new ApiException(
                    StatusCodes.Status502BadGateway,
                    "FIAS_PROVIDER_ERROR",
                    "Ошибка ФИАС",
                    "Ответ сервиса ФИАС не содержит токен авторизации.");
            }

            return tokenElement.GetString()!;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw new ApiException(
                StatusCodes.Status504GatewayTimeout,
                "FIAS_TIMEOUT",
                "ФИАС не ответил вовремя",
                "Сервис ФИАС не ответил за отведённое время. Повторите запрос позже.");
        }
        catch (HttpRequestException exception)
        {
            throw new ApiException(
                StatusCodes.Status503ServiceUnavailable,
                "FIAS_UNAVAILABLE",
                "ФИАС недоступен",
                "Не удалось подключиться к сервису ФИАС. Повторите запрос позже.",
                innerException: exception);
        }
        catch (IOException exception)
        {
            throw new ApiException(
                StatusCodes.Status503ServiceUnavailable,
                "FIAS_UNAVAILABLE",
                "ФИАС недоступен",
                "Не удалось получить ответ сервиса ФИАС. Повторите запрос позже.",
                innerException: exception);
        }
        catch (JsonException exception)
        {
            throw new ApiException(
                StatusCodes.Status502BadGateway,
                "FIAS_PROVIDER_ERROR",
                "Ошибка ФИАС",
                "Сервис ФИАС вернул некорректный ответ при получении токена.",
                innerException: exception);
        }
    }

    private Uri BuildAuthUri()
    {
        var builder = new UriBuilder(_options.AuthUrl);
        var existing = builder.Query.TrimStart('?');
        var query = $"url={Uri.EscapeDataString(_options.TokenScopeUrl)}";
        builder.Query = string.IsNullOrEmpty(existing) ? query : $"{existing}&{query}";
        return builder.Uri;
    }

    public void Dispose() => _gate.Dispose();
}
