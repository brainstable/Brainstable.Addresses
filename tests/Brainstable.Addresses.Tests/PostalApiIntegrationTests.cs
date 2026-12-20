using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Postal;

namespace Brainstable.Addresses.Tests;

public sealed class PostalApiIntegrationTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public PostalApiIntegrationTests()
    {
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task Postal_reference_refresh_lookup_and_status_return_postal_objects()
    {
        _factory.Postal.Handler = _ => Task.FromResult(Snapshot(
            Office("125009", "МОСКВА 9", "О", "МОСКВА", "МОСКВА", "2002-04-04"),
            Office("125009", "МОСКВА 9 (ДОПОЛНИТЕЛЬНЫЙ)", "О", "МОСКВА", "МОСКВА", "2010-01-01")));

        var refresh = await _client.PostAsync("/api/v1/postal-codes/refresh", content: null);

        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        using (var document = JsonDocument.Parse(await refresh.Content.ReadAsStringAsync()))
        {
            var root = document.RootElement;
            Assert.True(root.GetProperty("enabled").GetBoolean());
            Assert.Equal(2, root.GetProperty("recordCount").GetInt32());
            Assert.True(root.GetProperty("lastRefreshSucceeded").GetBoolean());
            Assert.NotNull(root.GetProperty("lastRefreshAt").GetString());
            Assert.Equal(
                "https://www.pochta.ru/assets/P_Indx_test.zip",
                root.GetProperty("sourceUrl").GetString());
        }

        var lookup = await _client.GetAsync("/api/v1/postal-codes/125009");

        Assert.Equal(HttpStatusCode.OK, lookup.StatusCode);
        Assert.Equal("application/json", lookup.Content.Headers.ContentType?.MediaType);
        using (var document = JsonDocument.Parse(await lookup.Content.ReadAsStringAsync()))
        {
            var root = document.RootElement;
            Assert.Equal("125009", root.GetProperty("index").GetString());
            Assert.NotNull(root.GetProperty("referenceUpdatedAt").GetString());
            var offices = root.GetProperty("offices");
            Assert.Equal(2, offices.GetArrayLength());
            var first = offices[0];
            Assert.Equal("МОСКВА 9", first.GetProperty("opsName").GetString());
            Assert.Equal("О", first.GetProperty("opsType").GetString());
            Assert.Equal("МОСКВА", first.GetProperty("region").GetString());
            Assert.Equal("МОСКВА", first.GetProperty("city").GetString());
            Assert.Equal("2002-04-04", first.GetProperty("actDate").GetString());
            Assert.Equal(JsonValueKind.Null, first.GetProperty("indexOld").ValueKind);
            Assert.Equal(
                "МОСКВА 9 (ДОПОЛНИТЕЛЬНЫЙ)",
                offices[1].GetProperty("opsName").GetString());
        }

        var status = await _client.GetAsync("/api/v1/postal-codes/status");

        Assert.Equal(HttpStatusCode.OK, status.StatusCode);
        using (var document = JsonDocument.Parse(await status.Content.ReadAsStringAsync()))
        {
            Assert.Equal(2, document.RootElement.GetProperty("recordCount").GetInt32());
            Assert.True(document.RootElement.GetProperty("enabled").GetBoolean());
        }
    }

    [Fact]
    public async Task Postal_lookup_validates_index_and_returns_not_found_for_unknown_code()
    {
        _factory.Postal.Handler = _ => Task.FromResult(Snapshot(
            Office("125009", "МОСКВА 9", "О", "МОСКВА", "МОСКВА", "2002-04-04")));
        await _client.PostAsync("/api/v1/postal-codes/refresh", content: null);

        var invalid = await _client.GetAsync("/api/v1/postal-codes/12345");

        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal("application/problem+json", invalid.Content.Headers.ContentType?.MediaType);
        using (var document = JsonDocument.Parse(await invalid.Content.ReadAsStringAsync()))
        {
            var root = document.RootElement;
            Assert.Equal("VALIDATION_ERROR", root.GetProperty("code").GetString());
            Assert.Contains(
                "шести цифр",
                root.GetProperty("errors").GetProperty("index")[0].GetString());
        }

        var missing = await _client.GetAsync("/api/v1/postal-codes/000000");

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using (var document = JsonDocument.Parse(await missing.Content.ReadAsStringAsync()))
        {
            var root = document.RootElement;
            Assert.Equal("POSTAL_CODE_NOT_FOUND", root.GetProperty("code").GetString());
            Assert.Equal(404, root.GetProperty("status").GetInt32());
            Assert.Contains("000000", root.GetProperty("detail").GetString());
        }
    }

    [Fact]
    public async Task Postal_refresh_failure_returns_status_with_error_and_keeps_api_available()
    {
        _factory.Postal.Handler = _ => throw new InvalidOperationException("Сервер Почты России недоступен.");

        var refresh = await _client.PostAsync("/api/v1/postal-codes/refresh", content: null);

        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        using var document = JsonDocument.Parse(await refresh.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.False(root.GetProperty("lastRefreshSucceeded").GetBoolean());
        Assert.Contains("Сервер Почты России недоступен", root.GetProperty("lastRefreshError").GetString());
        Assert.Equal(0, root.GetProperty("recordCount").GetInt32());

        var status = await _client.GetAsync("/api/v1/postal-codes/status");
        Assert.Equal(HttpStatusCode.OK, status.StatusCode);
    }

    public void Dispose() => _factory.Dispose();

    private static PostalReferenceSnapshot Snapshot(params PostalOffice[] offices) =>
        new(new Uri("https://www.pochta.ru/assets/P_Indx_test.zip"), offices);

    private static PostalOffice Office(
        string index,
        string opsName,
        string opsType,
        string region,
        string city,
        string actDate) => new()
        {
            Index = index,
            OpsName = opsName,
            OpsType = opsType,
            Region = region,
            City = city,
            ActDate = actDate,
        };
}
