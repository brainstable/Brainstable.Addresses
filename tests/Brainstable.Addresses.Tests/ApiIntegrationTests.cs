using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Geocoding;

namespace Brainstable.Addresses.Tests;

public sealed class ApiIntegrationTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public ApiIntegrationTests()
    {
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task Post_normalize_returns_canonical_address_and_components()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/v1/addresses/normalize",
            new { address = "г Москва, ул Тверская, д 7, кв 12" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;

        Assert.Equal("Россия, г. Москва, ул. Тверская, д. 7, кв. 12", root.GetProperty("normalizedAddress").GetString());
        Assert.Equal("г. Москва", root.GetProperty("components").GetProperty("locality").GetString());
        Assert.Equal("ул. Тверская", root.GetProperty("components").GetProperty("street").GetString());
        Assert.Equal("д. 7", root.GetProperty("components").GetProperty("house").GetString());
        Assert.Equal("кв. 12", root.GetProperty("components").GetProperty("apartment").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("components").GetProperty("postalCode").ValueKind);
        Assert.Empty(root.GetProperty("components").GetProperty("unclassified").EnumerateArray());
        Assert.Empty(root.GetProperty("warnings").EnumerateArray());
    }

    [Fact]
    public async Task Get_normalize_accepts_address_in_query_string()
    {
        var address = Uri.EscapeDataString("г Москва, ул Тверская, д 7");

        var response = await _client.GetAsync($"/api/v1/addresses/normalize?address={address}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(
            "Россия, г. Москва, ул. Тверская, д. 7",
            document.RootElement.GetProperty("normalizedAddress").GetString());
    }

    [Fact]
    public async Task Normalize_returns_422_problem_details_for_unrecognized_address()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/v1/addresses/normalize",
            new { address = "ыыы" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;

        Assert.Equal("ADDRESS_NOT_RECOGNIZED", root.GetProperty("code").GetString());
        Assert.Equal(422, root.GetProperty("status").GetInt32());
        Assert.Equal("Адрес не распознан", root.GetProperty("title").GetString());
        Assert.Equal("/api/v1/addresses/normalize", root.GetProperty("instance").GetString());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("detail").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task Post_normalize_returns_validation_problem_for_blank_address()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/v1/addresses/normalize",
            new { address = "   " });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;

        Assert.Equal("VALIDATION_ERROR", root.GetProperty("code").GetString());
        Assert.Equal(400, root.GetProperty("status").GetInt32());
        Assert.Equal(
            "Укажите адрес.",
            root.GetProperty("errors").GetProperty("address").EnumerateArray().Single().GetString());
    }

    [Fact]
    public async Task Geocode_returns_coordinates_and_normalized_address()
    {
        _factory.Geocoding.Handler = (_, _) =>
            Task.FromResult<GeocodingResult?>(CreateResult(GeocodePrecision.House));

        var response = await _client.PostAsJsonAsync(
            "/api/v1/addresses/geocode",
            new { address = "г Москва, ул Тверская, д 7", minPrecision = "house" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;

        Assert.Equal("Россия, г. Москва, ул. Тверская, д. 7", root.GetProperty("normalizedAddress").GetString());
        Assert.Equal(55.7583389, root.GetProperty("coordinates").GetProperty("latitude").GetDouble());
        Assert.Equal(37.6110096, root.GetProperty("coordinates").GetProperty("longitude").GetDouble());
        Assert.Equal("house", root.GetProperty("precision").GetString());
        Assert.Equal("nominatim", root.GetProperty("provider").GetString());
        Assert.Equal("195632678", root.GetProperty("providerPlaceId").GetString());
        Assert.Equal(
            "Центральный телеграф, 7, Тверская улица, Москва",
            root.GetProperty("matchedAddress").GetString());

        var request = Assert.Single(_factory.Geocoding.Requests);
        Assert.Equal("Россия, г. Москва, ул. Тверская, д. 7", request.NormalizedAddress);
        Assert.Equal("ул. Тверская", request.Components.Street);
        Assert.Equal("д. 7", request.Components.House);
    }

    [Fact]
    public async Task Get_geocode_returns_street_precision_result()
    {
        _factory.Geocoding.Handler = (_, _) =>
            Task.FromResult<GeocodingResult?>(CreateResult(GeocodePrecision.Street));
        var address = Uri.EscapeDataString("г. Москва, ул. Тверская");

        var response = await _client.GetAsync($"/api/v1/addresses/geocode?address={address}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.Equal("street", root.GetProperty("precision").GetString());
        Assert.Equal(55.7603529, root.GetProperty("coordinates").GetProperty("latitude").GetDouble());
        Assert.Equal(37.6108684, root.GetProperty("coordinates").GetProperty("longitude").GetDouble());
    }

    [Fact]
    public async Task Geocode_returns_422_when_precision_is_below_requested_minimum()
    {
        _factory.Geocoding.Handler = (_, _) =>
            Task.FromResult<GeocodingResult?>(CreateResult(GeocodePrecision.Street));
        var address = Uri.EscapeDataString("г. Москва, ул. Тверская");

        var response = await _client.GetAsync(
            $"/api/v1/addresses/geocode?address={address}&minPrecision=house");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.Equal("GEOCODING_PRECISION_TOO_LOW", root.GetProperty("code").GetString());
        Assert.Equal(422, root.GetProperty("status").GetInt32());
        Assert.Contains("улица", root.GetProperty("detail").GetString(), StringComparison.Ordinal);
        Assert.Contains("дом", root.GetProperty("detail").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Geocode_returns_404_problem_details_when_address_is_not_found()
    {
        _factory.Geocoding.Handler = (_, _) => Task.FromResult<GeocodingResult?>(null);

        var response = await _client.PostAsJsonAsync(
            "/api/v1/addresses/geocode",
            new { address = "г. Москва, ул. Несуществующая, д. 999" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("GEOCODING_NOT_FOUND", document.RootElement.GetProperty("code").GetString());
        Assert.Equal(404, document.RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Geocode_validates_missing_address_in_query_string()
    {
        var response = await _client.GetAsync("/api/v1/addresses/geocode");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.Equal("VALIDATION_ERROR", root.GetProperty("code").GetString());
        Assert.Contains(
            "Укажите адрес.",
            root.GetProperty("errors").GetProperty("address").EnumerateArray().Select(item => item.GetString()));
    }

    [Fact]
    public async Task Geocode_localizes_invalid_min_precision_in_query_string()
    {
        var address = Uri.EscapeDataString("г. Москва, ул. Тверская, д. 7");

        var response = await _client.GetAsync(
            $"/api/v1/addresses/geocode?address={address}&minPrecision=999");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.Equal("VALIDATION_ERROR", root.GetProperty("code").GetString());
        var message = root.GetProperty("errors").GetProperty("minPrecision").EnumerateArray().Single().GetString();
        Assert.NotNull(message);
        Assert.StartsWith("Недопустимое значение минимальной точности.", message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Geocode_localizes_invalid_min_precision_in_json_body()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/v1/addresses/geocode",
            new { address = "г. Москва, ул. Тверская, д. 7", minPrecision = "999" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.Equal("VALIDATION_ERROR", root.GetProperty("code").GetString());
        Assert.True(root.GetProperty("errors").TryGetProperty("minPrecision", out var errors));
        Assert.StartsWith(
            "Недопустимое значение минимальной точности.",
            errors.EnumerateArray().Single().GetString(),
            StringComparison.Ordinal);
        Assert.False(root.GetProperty("errors").TryGetProperty("request", out _));
    }

    [Fact]
    public async Task Post_rejects_too_long_address()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/v1/addresses/normalize",
            new { address = new string('а', AddressLimits.MaxLength + 1) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.Equal("VALIDATION_ERROR", root.GetProperty("code").GetString());
        Assert.Contains(
            "Адрес должен содержать от 1 до 500 символов.",
            root.GetProperty("errors").GetProperty("address").EnumerateArray().Select(item => item.GetString()));
    }

    [Fact]
    public async Task Post_rejects_malformed_json_with_russian_problem_details()
    {
        using var content = new StringContent("{", Encoding.UTF8, "application/json");

        var response = await _client.PostAsync("/api/v1/addresses/normalize", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.Equal("VALIDATION_ERROR", root.GetProperty("code").GetString());
        var message = root.GetProperty("errors").GetProperty("body").EnumerateArray().Single().GetString();
        Assert.Equal(
            "Тело запроса должно быть корректным JSON-объектом с допустимыми значениями полей.",
            message);
    }

    [Fact]
    public async Task Unexpected_exception_returns_generic_500_problem_without_details()
    {
        _factory.Geocoding.Handler = (_, _) =>
            Task.FromException<GeocodingResult?>(new InvalidOperationException("secret-internal-detail"));

        var response = await _client.PostAsJsonAsync(
            "/api/v1/addresses/geocode",
            new { address = "г. Москва, ул. Тверская, д. 7" });

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("secret-internal-detail", body, StringComparison.Ordinal);
        using var document = JsonDocument.Parse(body);
        Assert.Equal("INTERNAL_ERROR", document.RootElement.GetProperty("code").GetString());
        Assert.Equal(500, document.RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Health_openapi_and_documentation_endpoints_are_available()
    {
        var healthResponse = await _client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, healthResponse.StatusCode);
        using (var health = JsonDocument.Parse(await healthResponse.Content.ReadAsStringAsync()))
        {
            Assert.Equal("Healthy", health.RootElement.GetProperty("status").GetString());
            Assert.True(DateTimeOffset.TryParse(health.RootElement.GetProperty("timestamp").GetString(), out _));
        }

        var openApiResponse = await _client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, openApiResponse.StatusCode);
        using (var openApi = JsonDocument.Parse(await openApiResponse.Content.ReadAsStringAsync()))
        {
            var paths = openApi.RootElement.GetProperty("paths");
            Assert.True(paths.TryGetProperty("/api/v1/addresses/normalize", out _));
            Assert.True(paths.TryGetProperty("/api/v1/addresses/geocode", out _));
        }

        var docsResponse = await _client.GetAsync("/docs");
        Assert.Equal(HttpStatusCode.OK, docsResponse.StatusCode);
        Assert.Equal("text/html", docsResponse.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Brainstable.Addresses API", await docsResponse.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private static GeocodingResult CreateResult(GeocodePrecision precision) => new()
    {
        Latitude = precision == GeocodePrecision.House ? 55.7583389 : 55.7603529,
        Longitude = precision == GeocodePrecision.House ? 37.6110096 : 37.6108684,
        Precision = precision,
        Provider = "nominatim",
        ProviderPlaceId = precision == GeocodePrecision.House ? "195632678" : "195620459",
        MatchedAddress = precision == GeocodePrecision.House
            ? "Центральный телеграф, 7, Тверская улица, Москва"
            : "Тверская улица, Москва",
    };
}
