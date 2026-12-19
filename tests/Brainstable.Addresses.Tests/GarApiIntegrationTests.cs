using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Brainstable.Addresses.Errors;
using Brainstable.Addresses.Fias;
using Microsoft.AspNetCore.Http;

namespace Brainstable.Addresses.Tests;

public sealed class GarApiIntegrationTests : IDisposable
{
    private static readonly Guid HouseGuid = Guid.Parse("d5423634-d2e5-4f7f-86a9-6e20121a04f3");

    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public GarApiIntegrationTests()
    {
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task Post_gar_match_returns_exact_house_and_guid()
    {
        _factory.Fias.SearchHandler = _ =>
        [
            Item(42023943, HouseGuid, 10, "город Москва, улица Тверская, дом 7",
                postalCode: "125009"),
        ];

        var response = await _client.PostAsJsonAsync(
            "/api/v1/addresses/gar/match",
            new { address = "г. Москва, ул. Тверская, д. 7" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.Equal("Россия, г. Москва, ул. Тверская, д. 7", root.GetProperty("normalizedAddress").GetString());

        var gar = root.GetProperty("gar");
        Assert.Equal("exact", gar.GetProperty("status").GetString());
        Assert.Equal("house", gar.GetProperty("level").GetString());
        Assert.Equal(0.95, gar.GetProperty("confidence").GetDouble());
        var garObject = gar.GetProperty("object");
        Assert.Equal(42023943, garObject.GetProperty("objectId").GetInt64());
        Assert.Equal(HouseGuid.ToString("D"), garObject.GetProperty("objectGuid").GetString());
        Assert.Equal(10, garObject.GetProperty("objectLevelId").GetInt32());
        Assert.Equal("house", garObject.GetProperty("level").GetString());
        Assert.Equal("125009", garObject.GetProperty("postalCode").GetString());
        Assert.Equal("город Москва, улица Тверская, дом 7", garObject.GetProperty("fullName").GetString());
        var candidate = gar.GetProperty("candidates").EnumerateArray().Single();
        Assert.Equal(HouseGuid.ToString("D"), candidate.GetProperty("object").GetProperty("objectGuid").GetString());

        Assert.Equal(
            "Россия, г. Москва, ул. Тверская, д. 7",
            Assert.Single(_factory.Fias.SearchRequests));
    }

    [Fact]
    public async Task Post_gar_match_returns_ambiguous_candidates_without_selecting_one()
    {
        var firstGuid = Guid.Parse("b01844e6-103f-4564-9ffe-b444f545398e");
        var secondGuid = Guid.Parse("34e9067a-e183-47ed-a897-5def4ba43ca3");
        _factory.Fias.SearchHandler = _ =>
        [
            Item(14874801, firstGuid, 10, "город Москва, улица Щепкина, дом 47 строение 1"),
            Item(14839457, secondGuid, 10, "город Москва, улица Щепкина, дом 47 строение 2"),
            Item(177432977, Guid.NewGuid(), 9, "город Москва, улица Щепкина, земельный участок 47/1"),
        ];

        var response = await _client.PostAsJsonAsync(
            "/api/v1/addresses/gar/match",
            new { address = "г Москва, ул Щепкина, д. 47, к. 17" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var gar = document.RootElement.GetProperty("gar");
        Assert.Equal("ambiguous", gar.GetProperty("status").GetString());
        Assert.Equal("house", gar.GetProperty("level").GetString());
        Assert.Equal(JsonValueKind.Null, gar.GetProperty("object").ValueKind);
        Assert.Equal(JsonValueKind.Null, gar.GetProperty("confidence").ValueKind);
        var candidateGuids = gar.GetProperty("candidates").EnumerateArray()
            .Select(candidate => candidate.GetProperty("object").GetProperty("objectGuid").GetString())
            .ToArray();
        Assert.Equal(2, candidateGuids.Length);
        Assert.Equal(firstGuid.ToString("D"), candidateGuids[0]);
        Assert.Equal(secondGuid.ToString("D"), candidateGuids[1]);
    }

    [Fact]
    public async Task Post_gar_match_returns_not_found_without_404()
    {
        _factory.Fias.SearchHandler = _ => [];

        var response = await _client.PostAsJsonAsync(
            "/api/v1/addresses/gar/match",
            new { address = "г. Москва, ул. Несуществующая, д. 1" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var gar = document.RootElement.GetProperty("gar");
        Assert.Equal("notFound", gar.GetProperty("status").GetString());
        Assert.Equal("unknown", gar.GetProperty("level").GetString());
        Assert.Equal(JsonValueKind.Null, gar.GetProperty("object").ValueKind);
        Assert.Empty(gar.GetProperty("candidates").EnumerateArray());
    }

    [Fact]
    public async Task Post_gar_match_validates_blank_address()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/v1/addresses/gar/match",
            new { address = "   " });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.Equal("VALIDATION_ERROR", root.GetProperty("code").GetString());
        Assert.Contains(
            "Укажите адрес.",
            root.GetProperty("errors").GetProperty("address").EnumerateArray().Select(item => item.GetString()));
        Assert.Empty(_factory.Fias.SearchRequests);
    }

    [Fact]
    public async Task Post_gar_match_returns_problem_details_when_fias_is_unavailable()
    {
        _factory.Fias.SearchHandler = _ => throw new ApiException(
            StatusCodes.Status503ServiceUnavailable,
            "FIAS_UNAVAILABLE",
            "ФИАС недоступен",
            "Не удалось подключиться к сервису ФИАС.");

        var response = await _client.PostAsJsonAsync(
            "/api/v1/addresses/gar/match",
            new { address = "г. Москва, ул. Тверская, д. 7" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("FIAS_UNAVAILABLE", document.RootElement.GetProperty("code").GetString());
        Assert.Equal(503, document.RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Get_gar_object_by_guid_returns_object_or_404()
    {
        _factory.Fias.GuidHandler = requested =>
            requested == HouseGuid
                ?
                [
                    Item(42023943, HouseGuid, 10,
                        "Воронежская область, Борисоглебский район, село Чигорак, улица Центральная, дом 3",
                        postalCode: "397150"),
                ]
                : [];

        var foundResponse = await _client.GetAsync($"/api/v1/gar/objects/{HouseGuid:D}");
        Assert.Equal(HttpStatusCode.OK, foundResponse.StatusCode);
        using (var found = JsonDocument.Parse(await foundResponse.Content.ReadAsStringAsync()))
        {
            Assert.Equal(HouseGuid.ToString("D"), found.RootElement.GetProperty("objectGuid").GetString());
            Assert.Equal("house", found.RootElement.GetProperty("level").GetString());
            Assert.Equal("397150", found.RootElement.GetProperty("postalCode").GetString());
        }

        var missingGuid = Guid.NewGuid();
        var missingResponse = await _client.GetAsync($"/api/v1/gar/objects/{missingGuid:D}");
        Assert.Equal(HttpStatusCode.NotFound, missingResponse.StatusCode);
        Assert.Equal("application/problem+json", missingResponse.Content.Headers.ContentType?.MediaType);
        using var missing = JsonDocument.Parse(await missingResponse.Content.ReadAsStringAsync());
        Assert.Equal("GAR_OBJECT_NOT_FOUND", missing.RootElement.GetProperty("code").GetString());
        Assert.Equal(404, missing.RootElement.GetProperty("status").GetInt32());
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private static FiasAddressItem Item(
        long objectId,
        Guid objectGuid,
        int level,
        string fullName,
        bool isActive = true,
        string? postalCode = null) => new()
        {
            ObjectId = objectId,
            ObjectGuid = objectGuid,
            ObjectLevelId = level,
            RegionCode = 36,
            IsActive = isActive,
            FullName = fullName,
            Path = "1.2.3",
            AddressDetails = postalCode is null
                ? null
                : new FiasAddressDetails
                {
                    PostalCode = postalCode,
                    Okato = "20410000024",
                    Oktmo = "20710000216",
                    CadastralNumber = "36:04:2000005:90",
                },
            Hierarchy =
            [
                new FiasHierarchyItem
                {
                    ObjectId = 629541,
                    ObjectGuid = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                    ObjectLevelId = 8,
                    FullName = fullName.Contains("Щепкина", StringComparison.Ordinal)
                        ? "улица Щепкина"
                        : fullName.Contains("Тверская", StringComparison.Ordinal)
                            ? "улица Тверская"
                            : "улица Центральная",
                    FullNameShort = "ул. Тестовая",
                    ObjectType = "address_object",
                },
            ],
        };
}
