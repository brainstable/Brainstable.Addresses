using System.Net;
using System.Text.Json;
using Brainstable.Addresses.Errors;
using Microsoft.Extensions.Options;

namespace Brainstable.Addresses.Fias;

/// <summary>HTTP-клиент официального публичного API ФИАС (SPAS v2.0).</summary>
internal sealed class FiasClient : IFiasClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IFiasTokenProvider _tokenProvider;
    private readonly FiasOptions _options;
    private readonly ILogger<FiasClient> _logger;

    public FiasClient(
        IHttpClientFactory httpClientFactory,
        IFiasTokenProvider tokenProvider,
        IOptions<FiasOptions> options,
        ILogger<FiasClient> logger)
    {
        _httpClientFactory = httpClientFactory;
        _tokenProvider = tokenProvider;
        _options = options.Value;
        _logger = logger;
    }

    public Task<IReadOnlyList<FiasAddressItem>> SearchAddressItemsAsync(
        string searchString,
        CancellationToken cancellationToken)
    {
        var uri = BuildApiUri("SearchAddressItems", new Dictionary<string, string>
        {
            ["search_string"] = searchString,
            ["address_type"] = _options.AddressType.ToString(System.Globalization.CultureInfo.InvariantCulture),
        });

        return SendAsync(uri, cancellationToken);
    }

    public Task<IReadOnlyList<FiasAddressItem>> GetAddressItemsByGuidAsync(
        Guid objectGuid,
        CancellationToken cancellationToken)
    {
        var uri = BuildApiUri("GetAddressItemByGuid", new Dictionary<string, string>
        {
            ["object_guid"] = objectGuid.ToString("D"),
            ["address_type"] = _options.AddressType.ToString(System.Globalization.CultureInfo.InvariantCulture),
        });

        return SendAsync(uri, cancellationToken);
    }

    private async Task<IReadOnlyList<FiasAddressItem>> SendAsync(
        Uri uri,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var token = await _tokenProvider.GetTokenAsync(cancellationToken);

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));

            try
            {
                var client = _httpClientFactory.CreateClient(FiasHttpClients.Api);
                using var request = new HttpRequestMessage(HttpMethod.Get, uri);
                request.Headers.TryAddWithoutValidation("master-token", token);
                request.Headers.Accept.ParseAdd("application/json");

                using var response = await client.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    timeoutCts.Token);

                if (response.StatusCode == HttpStatusCode.Unauthorized && attempt == 0)
                {
                    _tokenProvider.Invalidate();
                    continue;
                }

                if (!response.IsSuccessStatusCode)
                {
                    if (response.StatusCode == HttpStatusCode.TooManyRequests)
                    {
                        var retryAfter = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(1);
                        throw new ApiException(
                            StatusCodes.Status503ServiceUnavailable,
                            "FIAS_BUSY",
                            "ФИАС временно недоступен",
                            "Сервис ФИАС ограничил частоту запросов. Повторите запрос позже.",
                            retryAfter);
                    }

                    throw new ApiException(
                        StatusCodes.Status502BadGateway,
                        "FIAS_PROVIDER_ERROR",
                        "Ошибка ФИАС",
                        $"Сервис ФИАС вернул HTTP {(int)response.StatusCode}.");
                }

                await using var stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token);
                var result = await JsonSerializer.DeserializeAsync<FiasAddressesResult>(
                    stream,
                    JsonOptions,
                    timeoutCts.Token);

                return result?.Addresses ?? [];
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
                _logger.LogWarning(exception, "Не удалось подключиться к API ФИАС.");
                throw new ApiException(
                    StatusCodes.Status503ServiceUnavailable,
                    "FIAS_UNAVAILABLE",
                    "ФИАС недоступен",
                    "Не удалось подключиться к сервису ФИАС. Повторите запрос позже.",
                    innerException: exception);
            }
            catch (IOException exception)
            {
                _logger.LogWarning(exception, "Ошибка ввода-вывода при обращении к API ФИАС.");
                throw new ApiException(
                    StatusCodes.Status503ServiceUnavailable,
                    "FIAS_UNAVAILABLE",
                    "ФИАС недоступен",
                    "Не удалось получить ответ сервиса ФИАС. Повторите запрос позже.",
                    innerException: exception);
            }
            catch (JsonException exception)
            {
                _logger.LogWarning(exception, "API ФИАС вернул некорректный JSON.");
                throw new ApiException(
                    StatusCodes.Status502BadGateway,
                    "FIAS_PROVIDER_ERROR",
                    "Ошибка ФИАС",
                    "Сервис ФИАС вернул ответ в неожиданном формате.",
                    innerException: exception);
            }
        }

        throw new ApiException(
            StatusCodes.Status502BadGateway,
            "FIAS_PROVIDER_ERROR",
            "Ошибка ФИАС",
            "Не удалось авторизоваться в сервисе ФИАС.");
    }

    private Uri BuildApiUri(string path, IReadOnlyDictionary<string, string> query)
    {
        var baseUrl = _options.BaseUrl.EndsWith('/') ? _options.BaseUrl : $"{_options.BaseUrl}/";
        var endpoint = new Uri(new Uri(baseUrl, UriKind.Absolute), path);
        var queryString = string.Join(
            '&',
            query.Select(pair => $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));
        var separator = string.IsNullOrEmpty(endpoint.Query) ? "?" : "&";
        return new Uri($"{endpoint.AbsoluteUri}{separator}{queryString}");
    }
}
