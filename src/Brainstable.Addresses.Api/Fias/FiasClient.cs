using System.Globalization;
using System.Net;
using System.Net.Http.Json;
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

    public async Task<IReadOnlyList<FiasAddressItem>> SearchAddressItemsAsync(
        string searchString,
        CancellationToken cancellationToken)
    {
        var result = await SendAsync<FiasAddressesResult>(
            () => CreateGetRequest(
                "SearchAddressItems",
                new Dictionary<string, string> { ["search_string"] = searchString }),
            cancellationToken);
        return result.Addresses ?? [];
    }

    public async Task<IReadOnlyList<FiasAddressItem>> GetAddressItemsByGuidAsync(
        Guid objectGuid,
        CancellationToken cancellationToken)
    {
        var result = await SendAsync<FiasAddressesResult>(
            () => CreateGetRequest(
                "GetAddressItemByGuid",
                new Dictionary<string, string> { ["object_guid"] = objectGuid.ToString("D") }),
            cancellationToken);
        return result.Addresses ?? [];
    }

    public async Task<IReadOnlyList<FiasHintItem>> GetAddressHintsAsync(
        string searchString,
        CancellationToken cancellationToken)
    {
        var result = await SendAsync<FiasHintsResult>(
            () => CreateGetRequest(
                "GetAddressHint",
                new Dictionary<string, string> { ["search_string"] = searchString }),
            cancellationToken);
        return result.Hints ?? [];
    }

    public async Task<IReadOnlyList<FiasAddressItem>> GetAddressItemsAsync(
        FiasAddressFilter filter,
        CancellationToken cancellationToken)
    {
        var result = await SendAsync<FiasAddressesResult>(
            () =>
            {
                var request = new HttpRequestMessage(
                    HttpMethod.Post,
                    BuildApiUri("GetAddressItems", new Dictionary<string, string>()));
                request.Content = JsonContent.Create(filter, options: JsonOptions);
                return request;
            },
            cancellationToken);
        return result.Addresses ?? [];
    }

    public async Task<IReadOnlyList<FiasAddressItem>> GetAddressItemsByCadastralNumberAsync(
        string cadastralNumber,
        CancellationToken cancellationToken)
    {
        var result = await SendAsync<FiasAddressesResult>(
            () => CreateGetRequest(
                "GetAddressItemByCadastralNumber",
                new Dictionary<string, string> { ["cadastral_number"] = cadastralNumber }),
            cancellationToken);
        return result.Addresses ?? [];
    }

    public async Task<bool> IsDescendantAsync(
        long ancestorId,
        long descendantId,
        CancellationToken cancellationToken)
    {
        var result = await SendAsync<FiasCheckResult>(
            () => CreateGetRequest(
                "IsDescendant",
                new Dictionary<string, string>
                {
                    ["ancestor"] = ancestorId.ToString(CultureInfo.InvariantCulture),
                    ["descendant"] = descendantId.ToString(CultureInfo.InvariantCulture),
                }),
            cancellationToken);
        return result.Check;
    }

    public async Task<bool> HasDescendantsAsync(
        long parentId,
        int upToLevel,
        CancellationToken cancellationToken)
    {
        var result = await SendAsync<FiasCheckResult>(
            () => CreateGetRequest(
                "HasDescendants",
                new Dictionary<string, string>
                {
                    ["parent"] = parentId.ToString(CultureInfo.InvariantCulture),
                    ["up_to_level"] = upToLevel.ToString(CultureInfo.InvariantCulture),
                }),
            cancellationToken);
        return result.Check;
    }

    private HttpRequestMessage CreateGetRequest(
        string operation,
        IReadOnlyDictionary<string, string> query)
    {
        var queryWithAddressType = new Dictionary<string, string>(query, StringComparer.Ordinal)
        {
            ["address_type"] = _options.AddressType.ToString(CultureInfo.InvariantCulture),
        };

        return new HttpRequestMessage(HttpMethod.Get, BuildApiUri(operation, queryWithAddressType));
    }

    private async Task<T> SendAsync<T>(
        Func<HttpRequestMessage> requestFactory,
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
                using var request = requestFactory();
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
                var result = await JsonSerializer.DeserializeAsync<T>(
                    stream,
                    JsonOptions,
                    timeoutCts.Token);

                return result ?? throw new ApiException(
                    StatusCodes.Status502BadGateway,
                    "FIAS_PROVIDER_ERROR",
                    "Ошибка ФИАС",
                    "Сервис ФИАС вернул пустой ответ.");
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
        if (query.Count == 0)
        {
            return endpoint;
        }

        var queryString = string.Join(
            '&',
            query.Select(pair => $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));
        var separator = string.IsNullOrEmpty(endpoint.Query) ? "?" : "&";
        return new Uri($"{endpoint.AbsoluteUri}{separator}{queryString}");
    }
}
