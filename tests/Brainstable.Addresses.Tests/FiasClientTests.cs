using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Brainstable.Addresses.Errors;
using Brainstable.Addresses.Fias;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Brainstable.Addresses.Tests;

public sealed class FiasClientTests
{
    private const string AddressJson = """
        {
          "addresses": [
            {
              "object_id": 42023943,
              "object_guid": "d5423634-d2e5-4f7f-86a9-6e20121a04f3",
              "object_level_id": 10,
              "region_code": 36,
              "is_active": true,
              "full_name": "Воронежская область, Борисоглебский район, село Чигорак, улица Центральная, дом 3",
              "path": "563094.568057.569003.629541.42023943",
              "address_details": {
                "postal_code": "397150",
                "okato": "20410000024",
                "oktmo": "20710000216",
                "kladr_code": null,
                "cadastral_number": "36:04:2000005:90"
              },
              "hierarchy": [
                {
                  "object_id": 629541,
                  "object_guid": "9c1e431e-3d2d-4890-b70c-7d57e25481f0",
                  "object_level_id": 8,
                  "full_name": "улица Центральная",
                  "full_name_short": "ул. Центральная",
                  "object_type": "address_object"
                }
              ]
            }
          ]
        }
        """;

    [Fact]
    public async Task Search_gets_token_caches_it_and_sends_master_token_and_query_parameters()
    {
        var (client, auth, api) = CreateClient();

        var first = await client.SearchAddressItemsAsync("Воронежская область, село Чигорак", CancellationToken.None);
        var second = await client.SearchAddressItemsAsync("Воронежская область, село Чигорак", CancellationToken.None);

        var item = Assert.Single(first);
        Assert.Single(second);
        Assert.Equal(42023943, item.ObjectId);
        Assert.Equal(Guid.Parse("d5423634-d2e5-4f7f-86a9-6e20121a04f3"), item.ObjectGuid);
        Assert.Equal(10, item.ObjectLevelId);
        Assert.Equal(36, item.RegionCode);
        Assert.True(item.IsActive);
        Assert.Equal("397150", item.AddressDetails?.PostalCode);
        Assert.Equal("20410000024", item.AddressDetails?.Okato);
        Assert.Equal("20710000216", item.AddressDetails?.Oktmo);
        Assert.Equal("36:04:2000005:90", item.AddressDetails?.CadastralNumber);
        var hierarchy = Assert.Single(item.Hierarchy!);
        Assert.Equal(8, hierarchy.ObjectLevelId);
        Assert.Equal("улица Центральная", hierarchy.FullName);
        Assert.Equal("ул. Центральная", hierarchy.FullNameShort);

        var authUri = Assert.Single(auth.RequestUris);
        Assert.Equal("https://fias.test/Home/GetSpasSettings", authUri.GetLeftPart(UriPartial.Path));
        Assert.Equal("https://fias.nalog.ru/", QueryHelpers.ParseQuery(authUri.Query)["url"].ToString());

        Assert.Equal(2, api.RequestUris.Count);
        var query = QueryHelpers.ParseQuery(api.RequestUris[0].Query);
        Assert.Equal("Воронежская область, село Чигорак", query["search_string"].ToString());
        Assert.Equal("1", query["address_type"].ToString());
        Assert.StartsWith("https://fias.test/api/spas/v2.0/SearchAddressItems?", api.RequestUris[0].AbsoluteUri);
        Assert.All(api.RequestHeaders, headers => Assert.Equal("token-1", headers["master-token"]));
        Assert.Equal("application/json", api.RequestHeaders[0]["Accept"]);
    }

    [Fact]
    public async Task Search_refreshes_token_and_retries_once_after_401()
    {
        var (client, auth, api) = CreateClient(
            authResponder: (_, call) => Task.FromResult(JsonResponse(TokenJson($"token-{call}"))),
            apiResponder: (_, call) => Task.FromResult(call == 1
                ? JsonResponse("""{"error":"unauthorized"}""", HttpStatusCode.Unauthorized)
                : JsonResponse(AddressJson)));

        var items = await client.SearchAddressItemsAsync("Чигорак", CancellationToken.None);

        Assert.Single(items);
        Assert.Equal(2, auth.RequestUris.Count);
        Assert.Equal(2, api.RequestUris.Count);
        Assert.Equal("token-1", api.RequestHeaders[0]["master-token"]);
        Assert.Equal("token-2", api.RequestHeaders[1]["master-token"]);
    }

    [Fact]
    public async Task GetByGuid_uses_object_guid_and_configured_address_type()
    {
        var (client, _, api) = CreateClient(configureOptions: options => options.AddressType = 2);
        var guid = Guid.Parse("d5423634-d2e5-4f7f-86a9-6e20121a04f3");

        var items = await client.GetAddressItemsByGuidAsync(guid, CancellationToken.None);

        Assert.Single(items);
        var request = Assert.Single(api.RequestUris);
        Assert.EndsWith("/GetAddressItemByGuid", request.AbsolutePath, StringComparison.Ordinal);
        var query = QueryHelpers.ParseQuery(request.Query);
        Assert.Equal(guid.ToString("D"), query["object_guid"].ToString());
        Assert.Equal("2", query["address_type"].ToString());
    }

    [Theory]
    [InlineData("429", 503, "FIAS_BUSY")]
    [InlineData("500", 502, "FIAS_PROVIDER_ERROR")]
    [InlineData("invalid-json", 502, "FIAS_PROVIDER_ERROR")]
    public async Task Search_maps_upstream_errors(string scenario, int expectedStatus, string expectedCode)
    {
        var (client, _, _) = CreateClient(apiResponder: (_, _) =>
        {
            if (scenario == "invalid-json")
            {
                return Task.FromResult(JsonResponse("{not-json"));
            }

            var status = scenario == "429" ? HttpStatusCode.TooManyRequests : HttpStatusCode.InternalServerError;
            var response = JsonResponse("error", status);
            if (status == HttpStatusCode.TooManyRequests)
            {
                response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(2));
            }

            return Task.FromResult(response);
        });

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            client.SearchAddressItemsAsync("Москва", CancellationToken.None));

        Assert.Equal(expectedStatus, exception.StatusCode);
        Assert.Equal(expectedCode, exception.Code);
        if (expectedCode == "FIAS_BUSY")
        {
            Assert.Equal(TimeSpan.FromSeconds(2), exception.RetryAfter);
        }
    }

    [Fact]
    public async Task Search_maps_network_error_to_503()
    {
        var (client, _, _) = CreateClient(apiResponder: (_, _) =>
            Task.FromException<HttpResponseMessage>(new HttpRequestException("network is down")));

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            client.SearchAddressItemsAsync("Москва", CancellationToken.None));

        Assert.Equal(503, exception.StatusCode);
        Assert.Equal("FIAS_UNAVAILABLE", exception.Code);
    }

    [Fact]
    public async Task Search_maps_timeout_to_504()
    {
        var (client, _, _) = CreateClient(apiResponder: (_, _) =>
            Task.FromException<HttpResponseMessage>(new TaskCanceledException("timeout")));

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            client.SearchAddressItemsAsync("Москва", CancellationToken.None));

        Assert.Equal(504, exception.StatusCode);
        Assert.Equal("FIAS_TIMEOUT", exception.Code);
    }

    [Fact]
    public async Task Search_maps_token_endpoint_failure_to_502()
    {
        var (client, _, _) = CreateClient(authResponder: (_, _) =>
            Task.FromResult(JsonResponse("forbidden", HttpStatusCode.Forbidden)));

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            client.SearchAddressItemsAsync("Москва", CancellationToken.None));

        Assert.Equal(502, exception.StatusCode);
        Assert.Equal("FIAS_PROVIDER_ERROR", exception.Code);
    }

    [Fact]
    public async Task Search_rejects_token_response_without_token()
    {
        var (client, _, _) = CreateClient(authResponder: (_, _) =>
            Task.FromResult(JsonResponse("""{"Url":"https://fias.nalog.ru/"}""")));

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            client.SearchAddressItemsAsync("Москва", CancellationToken.None));

        Assert.Equal(502, exception.StatusCode);
        Assert.Equal("FIAS_PROVIDER_ERROR", exception.Code);
    }

    [Fact]
    public async Task GetAddressHints_sends_search_string_and_reads_plain_hint_fields()
    {
        var (client, _, api) = CreateClient(
            apiResponder: (_, _) => Task.FromResult(JsonResponse("""
                {
                  "hints": [
                    {
                      "object_id": 57156938,
                      "path": "1405113.1410674.57156938",
                      "full_name": "г. Москва, ул. Тверская, д. 7",
                      "full_name_html": "г. <span class='highlight'>Москва</span>, ул. Тверская, д. 7"
                    }
                  ]
                }
                """)));

        var hints = await client.GetAddressHintsAsync("Москва, Тверская, 7", CancellationToken.None);

        var hint = Assert.Single(hints);
        Assert.Equal(57156938, hint.ObjectId);
        Assert.Equal("1405113.1410674.57156938", hint.Path);
        Assert.Equal("г. Москва, ул. Тверская, д. 7", hint.FullName);
        Assert.Contains("highlight", hint.FullNameHtml);
        var request = Assert.Single(api.RequestUris);
        Assert.EndsWith("/GetAddressHint", request.AbsolutePath, StringComparison.Ordinal);
        var query = QueryHelpers.ParseQuery(request.Query);
        Assert.Equal("Москва, Тверская, 7", query["search_string"].ToString());
        Assert.Equal("1", query["address_type"].ToString());
    }

    [Fact]
    public async Task GetAddressItems_posts_snake_case_filter_and_reads_addresses()
    {
        string? capturedBody = null;
        var (client, _, api) = CreateClient(apiResponder: async (request, _) =>
        {
            capturedBody = await request.Content!.ReadAsStringAsync();
            return JsonResponse(AddressJson);
        });

        var items = await client.GetAddressItemsAsync(
            new FiasAddressFilter
            {
                Path = "1405113.1410674",
                AddressLevel = 10,
                NamePart = "Тверская",
                AddressType = 1,
                IncludeDescendants = true,
                IncludeHist = false,
            },
            CancellationToken.None);

        var item = Assert.Single(items);
        Assert.Equal(42023943, item.ObjectId);
        var request = Assert.Single(api.RequestUris);
        Assert.EndsWith("/GetAddressItems", request.AbsolutePath, StringComparison.Ordinal);
        Assert.Equal(string.Empty, request.Query);
        Assert.NotNull(capturedBody);
        using var body = JsonDocument.Parse(capturedBody);
        var root = body.RootElement;
        Assert.Equal("1405113.1410674", root.GetProperty("path").GetString());
        Assert.Equal(10, root.GetProperty("address_level").GetInt32());
        Assert.Equal("Тверская", root.GetProperty("name_part").GetString());
        Assert.Equal(1, root.GetProperty("address_type").GetInt32());
        Assert.True(root.GetProperty("include_descendants").GetBoolean());
        Assert.False(root.GetProperty("include_hist").GetBoolean());
        Assert.Equal("application/json", api.RequestHeaders[0]["Accept"]);
    }

    [Fact]
    public async Task GetAddressItemsByCadastralNumber_sends_cadastral_query()
    {
        var (client, _, api) = CreateClient();

        var items = await client.GetAddressItemsByCadastralNumberAsync(
            "77:01:0001005:1026",
            CancellationToken.None);

        Assert.Single(items);
        var request = Assert.Single(api.RequestUris);
        Assert.EndsWith("/GetAddressItemByCadastralNumber", request.AbsolutePath, StringComparison.Ordinal);
        var query = QueryHelpers.ParseQuery(request.Query);
        Assert.Equal("77:01:0001005:1026", query["cadastral_number"].ToString());
        Assert.Equal("1", query["address_type"].ToString());
    }

    [Fact]
    public async Task IsDescendant_sends_ids_and_reads_check_result()
    {
        var (client, _, api) = CreateClient(
            configureOptions: options => options.AddressType = 2,
            apiResponder: (_, _) => Task.FromResult(JsonResponse("""{"success":true,"check":true}""")));

        var result = await client.IsDescendantAsync(1405113, 57156938, CancellationToken.None);

        Assert.True(result);
        var request = Assert.Single(api.RequestUris);
        Assert.EndsWith("/IsDescendant", request.AbsolutePath, StringComparison.Ordinal);
        var query = QueryHelpers.ParseQuery(request.Query);
        Assert.Equal("1405113", query["ancestor"].ToString());
        Assert.Equal("57156938", query["descendant"].ToString());
        Assert.Equal("2", query["address_type"].ToString());
    }

    [Fact]
    public async Task HasDescendants_sends_parent_level_and_reads_check_result()
    {
        var (client, _, api) = CreateClient(
            apiResponder: (_, _) => Task.FromResult(JsonResponse("""{"success":true,"check":false}""")));

        var result = await client.HasDescendantsAsync(1405113, 10, CancellationToken.None);

        Assert.False(result);
        var request = Assert.Single(api.RequestUris);
        Assert.EndsWith("/HasDescendants", request.AbsolutePath, StringComparison.Ordinal);
        var query = QueryHelpers.ParseQuery(request.Query);
        Assert.Equal("1405113", query["parent"].ToString());
        Assert.Equal("10", query["up_to_level"].ToString());
        Assert.Equal("1", query["address_type"].ToString());
    }

    private static (FiasClient Client, StubHttpMessageHandler Auth, StubHttpMessageHandler Api) CreateClient(
        Func<HttpRequestMessage, int, Task<HttpResponseMessage>>? authResponder = null,
        Func<HttpRequestMessage, int, Task<HttpResponseMessage>>? apiResponder = null,
        Action<FiasOptions>? configureOptions = null)
    {
        var options = new FiasOptions
        {
            BaseUrl = "https://fias.test/api/spas/v2.0/",
            AuthUrl = "https://fias.test/Home/GetSpasSettings",
            TokenScopeUrl = "https://fias.nalog.ru/",
            AddressType = 1,
            TimeoutSeconds = 2,
            TokenLifetimeMinutes = 50,
        };
        configureOptions?.Invoke(options);

        var auth = new StubHttpMessageHandler(authResponder ??
            ((_, _) => Task.FromResult(JsonResponse(TokenJson("token-1")))));
        var api = new StubHttpMessageHandler(apiResponder ??
            ((_, _) => Task.FromResult(JsonResponse(AddressJson))));

        var factory = new StubHttpClientFactory(new Dictionary<string, HttpMessageHandler>
        {
            [FiasHttpClients.Auth] = auth,
            [FiasHttpClients.Api] = api,
        });
        var wrappedOptions = Options.Create(options);
        var tokenProvider = new FiasTokenProvider(factory, wrappedOptions, TimeProvider.System);
        var client = new FiasClient(
            factory,
            tokenProvider,
            wrappedOptions,
            NullLogger<FiasClient>.Instance);

        return (client, auth, api);
    }

    private static string TokenJson(string token) =>
        JsonSerializer.Serialize(new { Url = "https://fias.nalog.ru/", Token = token });

    private static HttpResponseMessage JsonResponse(
        string json,
        HttpStatusCode statusCode = HttpStatusCode.OK) =>
        StubHttpMessageHandler.JsonResponse(json, statusCode);
}
