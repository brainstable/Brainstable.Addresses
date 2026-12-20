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

    [Fact]
    public async Task Get_gar_hints_returns_plain_text_hints_and_validates_query()
    {
        _factory.Fias.HintHandler = query =>
        [
            new FiasHintItem
            {
                ObjectId = 57156938,
                Path = "1405113.1410674.57156938",
                FullName = "г. Москва, ул. Тверская, д. 7",
                FullNameHtml = "г. <span class='highlight'>Москва</span>, ул. Тверская, д. 7",
            },
        ];

        var response = await _client.GetAsync(
            "/api/v1/gar/hints?query=" + Uri.EscapeDataString("  Москва, Тверская  "));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.Equal("Москва, Тверская", root.GetProperty("query").GetString());
        var hint = root.GetProperty("hints").EnumerateArray().Single();
        Assert.Equal(57156938, hint.GetProperty("objectId").GetInt64());
        Assert.Equal("1405113.1410674.57156938", hint.GetProperty("path").GetString());
        Assert.Equal("г. Москва, ул. Тверская, д. 7", hint.GetProperty("fullName").GetString());
        Assert.False(hint.TryGetProperty("fullNameHtml", out _));
        Assert.Equal("Москва, Тверская", Assert.Single(_factory.Fias.HintRequests));

        var invalidResponse = await _client.GetAsync("/api/v1/gar/hints?query=" + Uri.EscapeDataString("  "));
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);
        using var invalid = JsonDocument.Parse(await invalidResponse.Content.ReadAsStringAsync());
        Assert.Equal("VALIDATION_ERROR", invalid.RootElement.GetProperty("code").GetString());
        Assert.Contains(
            "Укажите часть адреса для подсказки.",
            invalid.RootElement.GetProperty("errors").GetProperty("query")
                .EnumerateArray().Select(item => item.GetString()));
    }

    [Fact]
    public async Task Post_gar_items_maps_filter_limits_result_and_requires_path_or_name_part()
    {
        _factory.Fias.ItemsHandler = _ =>
        [
            Item(1, Guid.NewGuid(), 10, "город Москва, улица Тверская, дом 1"),
            Item(2, Guid.NewGuid(), 10, "город Москва, улица Тверская, дом 2"),
            Item(3, Guid.NewGuid(), 10, "город Москва, улица Тверская, дом 3"),
        ];

        var response = await _client.PostAsJsonAsync(
            "/api/v1/gar/items",
            new
            {
                path = "1405113.1410674",
                namePart = "Тверская",
                addressLevel = 10,
                includeDescendants = true,
                limit = 2,
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.Equal(2, root.GetProperty("items").GetArrayLength());
        Assert.True(root.GetProperty("hasMore").GetBoolean());
        Assert.Equal(1, root.GetProperty("items")[0].GetProperty("objectId").GetInt64());
        var filter = Assert.Single(_factory.Fias.ItemsRequests);
        Assert.Equal("1405113.1410674", filter.Path);
        Assert.Equal("Тверская", filter.NamePart);
        Assert.Equal(10, filter.AddressLevel);
        Assert.Equal(1, filter.AddressType);
        Assert.True(filter.IncludeDescendants);
        Assert.Null(filter.IncludeHist);

        var invalidResponse = await _client.PostAsJsonAsync("/api/v1/gar/items", new { limit = 2 });
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);
        using var invalid = JsonDocument.Parse(await invalidResponse.Content.ReadAsStringAsync());
        Assert.Equal("VALIDATION_ERROR", invalid.RootElement.GetProperty("code").GetString());
        Assert.True(invalid.RootElement.GetProperty("errors").TryGetProperty("path", out _));
    }

    [Fact]
    public async Task Get_gar_object_by_cadastral_number_returns_list_or_404()
    {
        _factory.Fias.CadastralHandler = number => number == "77:01:0001005:1026"
            ?
            [
                Item(
                    57156938,
                    HouseGuid,
                    10,
                    "город Москва, улица Тверская, дом 7",
                    postalCode: "125009"),
            ]
            : [];

        var response = await _client.GetAsync(
            "/api/v1/gar/objects/by-cadastral-number?cadastralNumber=" +
            Uri.EscapeDataString("77:01:0001005:1026"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var item = document.RootElement.GetProperty("items").EnumerateArray().Single();
        Assert.Equal(HouseGuid.ToString("D"), item.GetProperty("objectGuid").GetString());
        Assert.Equal("77:01:0001005:1026", Assert.Single(_factory.Fias.CadastralRequests));

        var missingResponse = await _client.GetAsync(
            "/api/v1/gar/objects/by-cadastral-number?cadastralNumber=" +
            Uri.EscapeDataString("77:01:0000000:0"));
        Assert.Equal(HttpStatusCode.NotFound, missingResponse.StatusCode);
        using var missing = JsonDocument.Parse(await missingResponse.Content.ReadAsStringAsync());
        Assert.Equal("GAR_OBJECT_NOT_FOUND", missing.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Gar_hierarchy_checks_return_results_and_validate_ids()
    {
        _factory.Fias.IsDescendantHandler = (ancestor, descendant) =>
            ancestor == 1405113 && descendant == 57156938;
        _factory.Fias.HasDescendantsHandler = (parent, level) =>
            parent == 1405113 && level == 10;

        var descendantResponse = await _client.GetAsync(
            "/api/v1/gar/hierarchy/is-descendant?ancestorId=1405113&descendantId=57156938");
        Assert.Equal(HttpStatusCode.OK, descendantResponse.StatusCode);
        using (var descendant = JsonDocument.Parse(await descendantResponse.Content.ReadAsStringAsync()))
        {
            Assert.True(descendant.RootElement.GetProperty("isDescendant").GetBoolean());
            Assert.Equal(1405113, descendant.RootElement.GetProperty("ancestorId").GetInt64());
            Assert.Equal(57156938, descendant.RootElement.GetProperty("descendantId").GetInt64());
        }

        var childrenResponse = await _client.GetAsync(
            "/api/v1/gar/hierarchy/has-descendants?parentId=1405113&upToLevel=10");
        Assert.Equal(HttpStatusCode.OK, childrenResponse.StatusCode);
        using (var children = JsonDocument.Parse(await childrenResponse.Content.ReadAsStringAsync()))
        {
            Assert.True(children.RootElement.GetProperty("hasDescendants").GetBoolean());
            Assert.Equal(1405113, children.RootElement.GetProperty("parentId").GetInt64());
            Assert.Equal(10, children.RootElement.GetProperty("upToLevel").GetInt32());
        }

        Assert.Equal((1405113L, 57156938L), Assert.Single(_factory.Fias.DescendantRequests));
        Assert.Equal((1405113L, 10), Assert.Single(_factory.Fias.HasDescendantsRequests));

        var invalidResponse = await _client.GetAsync(
            "/api/v1/gar/hierarchy/is-descendant?ancestorId=0&descendantId=57156938");
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);
        using var invalid = JsonDocument.Parse(await invalidResponse.Content.ReadAsStringAsync());
        Assert.Equal("VALIDATION_ERROR", invalid.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Gar_match_populates_local_index_and_refresh_tracks_changes()
    {
        _factory.Fias.SearchHandler = _ =>
        [
            Item(
                57156938,
                HouseGuid,
                10,
                "город Москва, улица Тверская, дом 7",
                postalCode: "125009"),
        ];

        var matchResponse = await _client.PostAsJsonAsync(
            "/api/v1/addresses/gar/match",
            new { address = "г. Москва, ул. Тверская, д. 7" });
        Assert.Equal(HttpStatusCode.OK, matchResponse.StatusCode);

        var statusResponse = await _client.GetAsync("/api/v1/gar/index/status");
        Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);
        using (var status = JsonDocument.Parse(await statusResponse.Content.ReadAsStringAsync()))
        {
            Assert.True(status.RootElement.GetProperty("enabled").GetBoolean());
            Assert.Equal(1, status.RootElement.GetProperty("indexedObjects").GetInt32());
            Assert.Equal(1, status.RootElement.GetProperty("changeCount").GetInt32());
        }

        var localResponse = await _client.GetAsync($"/api/v1/gar/index/objects/{HouseGuid:D}");
        Assert.Equal(HttpStatusCode.OK, localResponse.StatusCode);
        using (var local = JsonDocument.Parse(await localResponse.Content.ReadAsStringAsync()))
        {
            Assert.Equal(HouseGuid.ToString("D"), local.RootElement.GetProperty("objectGuid").GetString());
            Assert.Equal("город Москва, улица Тверская, дом 7", local.RootElement.GetProperty("fullName").GetString());
        }

        var firstChangesResponse = await _client.GetAsync("/api/v1/gar/index/changes");
        Assert.Equal(HttpStatusCode.OK, firstChangesResponse.StatusCode);
        using (var changes = JsonDocument.Parse(await firstChangesResponse.Content.ReadAsStringAsync()))
        {
            var change = changes.RootElement.GetProperty("items").EnumerateArray().Single();
            Assert.Equal("discovered", change.GetProperty("changeType").GetString());
            Assert.Equal(HouseGuid.ToString("D"), change.GetProperty("objectGuid").GetString());
            Assert.Equal("match", change.GetProperty("source").GetString());
        }

        _factory.Fias.GuidHandler = requested => requested == HouseGuid
            ?
            [
                Item(
                    57156938,
                    HouseGuid,
                    10,
                    "город Москва, улица Тверская, дом 7",
                    postalCode: "125010"),
            ]
            : [];
        var refreshResponse = await _client.PostAsync("/api/v1/gar/index/refresh", content: null);
        Assert.Equal(HttpStatusCode.OK, refreshResponse.StatusCode);
        using (var refresh = JsonDocument.Parse(await refreshResponse.Content.ReadAsStringAsync()))
        {
            Assert.Equal(1, refresh.RootElement.GetProperty("checked").GetInt32());
            Assert.Equal(1, refresh.RootElement.GetProperty("updated").GetInt32());
            Assert.Equal(0, refresh.RootElement.GetProperty("unchanged").GetInt32());
            Assert.Equal(0, refresh.RootElement.GetProperty("failed").GetInt32());
        }

        var updatedChangesResponse = await _client.GetAsync("/api/v1/gar/index/changes");
        using (var changes = JsonDocument.Parse(await updatedChangesResponse.Content.ReadAsStringAsync()))
        {
            var items = changes.RootElement.GetProperty("items").EnumerateArray().ToArray();
            Assert.Equal(2, items.Length);
            Assert.Equal("updated", items[0].GetProperty("changeType").GetString());
            Assert.Contains(
                "postalCode",
                items[0].GetProperty("changedFields").EnumerateArray().Select(item => item.GetString()));
            Assert.Equal("refresh", items[0].GetProperty("source").GetString());
        }

        var updatedStatusResponse = await _client.GetAsync("/api/v1/gar/index/status");
        using (var status = JsonDocument.Parse(await updatedStatusResponse.Content.ReadAsStringAsync()))
        {
            Assert.Equal(1, status.RootElement.GetProperty("indexedObjects").GetInt32());
            Assert.Equal(2, status.RootElement.GetProperty("changeCount").GetInt32());
            Assert.True(status.RootElement.GetProperty("lastRefreshSucceeded").GetBoolean());
            Assert.Equal(JsonValueKind.String, status.RootElement.GetProperty("lastRefreshAt").ValueKind);
        }

        var missingResponse = await _client.GetAsync($"/api/v1/gar/index/objects/{Guid.NewGuid():D}");
        Assert.Equal(HttpStatusCode.NotFound, missingResponse.StatusCode);
        using (var missing = JsonDocument.Parse(await missingResponse.Content.ReadAsStringAsync()))
        {
            Assert.Equal("GAR_INDEX_OBJECT_NOT_FOUND", missing.RootElement.GetProperty("code").GetString());
        }

        var invalidQueryResponse = await _client.GetAsync("/api/v1/gar/index/changes?limit=0");
        Assert.Equal(HttpStatusCode.BadRequest, invalidQueryResponse.StatusCode);
        using (var invalid = JsonDocument.Parse(await invalidQueryResponse.Content.ReadAsStringAsync()))
        {
            Assert.Equal("VALIDATION_ERROR", invalid.RootElement.GetProperty("code").GetString());
            Assert.True(invalid.RootElement.GetProperty("errors").TryGetProperty("limit", out _));
        }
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
