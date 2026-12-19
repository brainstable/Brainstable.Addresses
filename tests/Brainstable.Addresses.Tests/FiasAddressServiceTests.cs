using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Errors;
using Brainstable.Addresses.Fias;
using Brainstable.Addresses.Normalization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Brainstable.Addresses.Tests;

public sealed class FiasAddressServiceTests
{
    private const string ChigorakHouseGuid = "d5423634-d2e5-4f7f-86a9-6e20121a04f3";
    private const string OrenburgPremisesGuid = "c40774fe-e97a-439c-8276-234e09834d76";
    private const string ShchepkinaHouse1Guid = "b01844e6-103f-4564-9ffe-b444f545398e";
    private const string ShchepkinaHouse2Guid = "34e9067a-e183-47ed-a897-5def4ba43ca3";
    private const string TverskayaStreetGuid = "11111111-1111-1111-1111-111111111111";

    [Fact]
    public async Task Match_returns_exact_house_and_guid_for_chigorak()
    {
        var client = new StubFiasClient
        {
            SearchHandler = _ =>
            [
                Item(91404851, "22222222-2222-2222-2222-222222222222", 9,
                    "Воронежская область, Борисоглебский район, село Чигорак, " +
                    "улица Центральная, земельный участок 3"),
                Item(42023943, ChigorakHouseGuid, 10,
                    "Воронежская область, Борисоглебский район, село Чигорак, улица Центральная, дом 3",
                    postalCode: "397150",
                    cadastralNumber: "36:04:2000005:90",
                    hierarchy:
                    [
                        Hierarchy(569003, "33333333-3333-3333-3333-333333333333", 6, "село Чигорак"),
                        Hierarchy(629541, "44444444-4444-4444-4444-444444444444", 8, "улица Центральная"),
                        Hierarchy(42023943, ChigorakHouseGuid, 10, "дом 3"),
                    ]),
            ],
        };
        var service = CreateService(client);

        var result = await service.MatchAsync(
            "397150, Воронежская обл., Борисоглебский р-н, с. Чигорак, ул. Центральная, д. 3",
            includeInactive: false,
            CancellationToken.None);

        Assert.Equal(GarMatchStatus.Exact, result.Gar.Status);
        Assert.Equal(GarObjectLevel.House, result.Gar.Level);
        Assert.Equal(0.95, result.Gar.Confidence);
        Assert.NotNull(result.Gar.Object);
        Assert.Equal(42023943, result.Gar.Object.ObjectId);
        Assert.Equal(Guid.Parse(ChigorakHouseGuid), result.Gar.Object.ObjectGuid);
        Assert.Equal("397150", result.Gar.Object.PostalCode);
        Assert.Equal("36:04:2000005:90", result.Gar.Object.CadastralNumber);
        Assert.Equal("дом 3", result.Gar.Object.Hierarchy[^1].FullName);
        Assert.Equal(GarObjectLevel.Street, result.Gar.Object.Hierarchy[1].Level);
        var candidate = Assert.Single(result.Gar.Candidates);
        Assert.Equal(Guid.Parse(ChigorakHouseGuid), candidate.Object.ObjectGuid);
        Assert.Equal(0.95, candidate.Confidence);
        Assert.Equal(
            "397150, Россия, Воронежская обл., Борисоглебский р-н, с. Чигорак, ул. Центральная, д. 3",
            Assert.Single(client.SearchRequests));
    }

    [Fact]
    public async Task Match_returns_partial_house_when_requested_building_is_not_confirmed()
    {
        var client = new StubFiasClient
        {
            SearchHandler = _ =>
            [
                Item(42023943, ChigorakHouseGuid, 10,
                    "Воронежская область, Борисоглебский район, село Чигорак, улица Центральная, дом 3",
                    postalCode: "397150",
                    hierarchy:
                    [
                        Hierarchy(629541, "44444444-4444-4444-4444-444444444444", 8, "улица Центральная"),
                    ]),
            ],
        };
        var service = CreateService(client);

        var result = await service.MatchAsync(
            "397150, Воронежская обл., Борисоглебский р-н, с. Чигорак, ул. Центральная, д. 3, к. 2",
            includeInactive: false,
            CancellationToken.None);

        Assert.Equal(GarMatchStatus.Partial, result.Gar.Status);
        Assert.Equal(GarObjectLevel.House, result.Gar.Level);
        Assert.Equal(0.75, result.Gar.Confidence);
        Assert.Equal(Guid.Parse(ChigorakHouseGuid), result.Gar.Object?.ObjectGuid);
        Assert.Single(result.Gar.Candidates);
        Assert.Equal(
            "397150, Россия, Воронежская обл., Борисоглебский р-н, с. Чигорак, " +
            "ул. Центральная, д. 3, корп. 2",
            Assert.Single(client.SearchRequests));
    }

    [Fact]
    public async Task Match_prefers_exact_premises_and_ignores_asterisks_and_unclassified_code()
    {
        var client = new StubFiasClient
        {
            SearchHandler = _ =>
            [
                Item(68140956, "55555555-5555-5555-5555-555555555555", 10,
                    "город Москва, улица Оренбургская, дом 20 корпус 2",
                    hierarchy:
                    [
                        Hierarchy(1406175, "66666666-6666-6666-6666-666666666666", 8, "улица Оренбургская"),
                    ]),
                Item(68162829, OrenburgPremisesGuid, 11,
                    "город Москва, улица Оренбургская, дом 20 корпус 2, квартира 122",
                    postalCode: "111622",
                    hierarchy:
                    [
                        Hierarchy(1406175, "66666666-6666-6666-6666-666666666666", 8, "улица Оренбургская"),
                        Hierarchy(68140956, "55555555-5555-5555-5555-555555555555", 10, "дом 20 корпус 2"),
                    ]),
            ],
        };
        var service = CreateService(client);

        var result = await service.MatchAsync(
            "******, Г.МОСКВА, Е-621, УЛ.ОРЕНБУРГСКАЯ, Д.20, К.2, КВ.122",
            includeInactive: false,
            CancellationToken.None);

        Assert.Equal(GarMatchStatus.Exact, result.Gar.Status);
        Assert.Equal(GarObjectLevel.Premises, result.Gar.Level);
        Assert.Equal(0.95, result.Gar.Confidence);
        Assert.Equal(Guid.Parse(OrenburgPremisesGuid), result.Gar.Object?.ObjectGuid);
        Assert.Equal("111622", result.Gar.Object?.PostalCode);
        Assert.Equal(["Е-621"], result.Components.Unclassified);
        Assert.Equal(
            "Россия, г. Москва, ул. Оренбургская, д. 20, корп. 2, кв. 122",
            Assert.Single(client.SearchRequests));
    }

    [Fact]
    public async Task Match_returns_ambiguous_house_candidates_when_building_is_not_found()
    {
        var client = new StubFiasClient
        {
            SearchHandler = _ =>
            [
                Item(177432977, "77777777-7777-7777-7777-777777777777", 9,
                    "город Москва, улица Щепкина, земельный участок 47/1"),
                Item(14874801, ShchepkinaHouse1Guid, 10,
                    "город Москва, улица Щепкина, дом 47 строение 1",
                    hierarchy:
                    [
                        Hierarchy(1416414, "88888888-8888-8888-8888-888888888888", 8, "улица Щепкина"),
                    ]),
                Item(14839457, ShchepkinaHouse2Guid, 10,
                    "город Москва, улица Щепкина, дом 47 строение 2",
                    hierarchy:
                    [
                        Hierarchy(1416414, "88888888-8888-8888-8888-888888888888", 8, "улица Щепкина"),
                    ]),
            ],
        };
        var service = CreateService(client);

        var result = await service.MatchAsync(
            "г Москва, ул Щепкина, д. 47, к. 17",
            includeInactive: false,
            CancellationToken.None);

        Assert.Equal(GarMatchStatus.Ambiguous, result.Gar.Status);
        Assert.Equal(GarObjectLevel.House, result.Gar.Level);
        Assert.Null(result.Gar.Confidence);
        Assert.Null(result.Gar.Object);
        Assert.Equal(
            [Guid.Parse(ShchepkinaHouse1Guid), Guid.Parse(ShchepkinaHouse2Guid)],
            result.Gar.Candidates.Select(candidate => candidate.Object.ObjectGuid).ToArray());
        Assert.All(result.Gar.Candidates, candidate => Assert.Equal(0.5, candidate.Confidence));
        Assert.DoesNotContain(
            result.Gar.Candidates,
            candidate => candidate.Object.ObjectLevelId == 9);
    }

    [Fact]
    public async Task Match_returns_partial_street_when_requested_house_is_not_found()
    {
        var client = new StubFiasClient
        {
            SearchHandler = _ =>
            [
                Item(100, TverskayaStreetGuid, 8, "город Москва, улица Тверская"),
            ],
        };
        var service = CreateService(client);

        var result = await service.MatchAsync(
            "г. Москва, ул. Тверская, д. 999",
            includeInactive: false,
            CancellationToken.None);

        Assert.Equal(GarMatchStatus.Partial, result.Gar.Status);
        Assert.Equal(GarObjectLevel.Street, result.Gar.Level);
        Assert.Equal(0.55, result.Gar.Confidence);
        Assert.Equal(Guid.Parse(TverskayaStreetGuid), result.Gar.Object?.ObjectGuid);
        Assert.Single(result.Gar.Candidates);
    }

    [Fact]
    public async Task Match_returns_exact_street_when_house_is_not_requested()
    {
        var client = new StubFiasClient
        {
            SearchHandler = _ =>
            [
                Item(100, TverskayaStreetGuid, 8, "город Москва, улица Тверская"),
            ],
        };
        var service = CreateService(client);

        var result = await service.MatchAsync(
            "г. Москва, ул. Тверская",
            includeInactive: false,
            CancellationToken.None);

        Assert.Equal(GarMatchStatus.Exact, result.Gar.Status);
        Assert.Equal(GarObjectLevel.Street, result.Gar.Level);
        Assert.Equal(0.95, result.Gar.Confidence);
        Assert.Equal(Guid.Parse(TverskayaStreetGuid), result.Gar.Object?.ObjectGuid);
    }

    [Fact]
    public async Task Match_returns_not_found_when_there_are_no_candidates()
    {
        var client = new StubFiasClient();
        var service = CreateService(client);

        var result = await service.MatchAsync(
            "г. Москва, ул. Несуществующая, д. 1",
            includeInactive: false,
            CancellationToken.None);

        Assert.Equal(GarMatchStatus.NotFound, result.Gar.Status);
        Assert.Equal(GarObjectLevel.Unknown, result.Gar.Level);
        Assert.Null(result.Gar.Confidence);
        Assert.Null(result.Gar.Object);
        Assert.Empty(result.Gar.Candidates);
    }

    [Fact]
    public async Task Match_filters_inactive_objects_and_deduplicates_guids()
    {
        const string inactiveGuid = "99999999-9999-9999-9999-999999999999";
        var client = new StubFiasClient
        {
            SearchHandler = _ =>
            [
                Item(1, inactiveGuid, 10, "город Москва, улица Тверская, дом 7", isActive: false,
                    hierarchy: [Hierarchy(100, TverskayaStreetGuid, 8, "улица Тверская")]),
                Item(2, "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa", 10,
                    "город Москва, улица Тверская, дом 7",
                    hierarchy: [Hierarchy(100, TverskayaStreetGuid, 8, "улица Тверская")]),
                Item(2, "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa", 10,
                    "город Москва, улица Тверская, дом 7",
                    hierarchy: [Hierarchy(100, TverskayaStreetGuid, 8, "улица Тверская")]),
            ],
        };
        var service = CreateService(client);

        var activeOnly = await service.MatchAsync(
            "г. Москва, ул. Тверская, д. 7",
            includeInactive: false,
            CancellationToken.None);
        var withInactive = await service.MatchAsync(
            "г. Москва, ул. Тверская, д. 7",
            includeInactive: true,
            CancellationToken.None);

        Assert.Equal(GarMatchStatus.Exact, activeOnly.Gar.Status);
        Assert.Equal(
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            activeOnly.Gar.Object?.ObjectGuid);
        Assert.Single(activeOnly.Gar.Candidates);

        Assert.Equal(GarMatchStatus.Ambiguous, withInactive.Gar.Status);
        Assert.Equal(2, withInactive.Gar.Candidates.Count);
        Assert.Contains(
            withInactive.Gar.Candidates,
            candidate => candidate.Object.ObjectGuid == Guid.Parse(inactiveGuid));
    }

    [Fact]
    public async Task Match_caches_result_for_same_normalized_address()
    {
        var client = new StubFiasClient
        {
            SearchHandler = _ =>
            [
                Item(10, "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb", 10,
                    "город Москва, улица Тверская, дом 7",
                    hierarchy: [Hierarchy(100, TverskayaStreetGuid, 8, "улица Тверская")]),
            ],
        };
        var service = CreateService(client, options => options.MatchCacheMinutes = 60);

        var first = await service.MatchAsync(
            "г. Москва, ул. Тверская, д. 7",
            includeInactive: false,
            CancellationToken.None);
        var second = await service.MatchAsync(
            "г Москва, ул Тверская, д 7",
            includeInactive: false,
            CancellationToken.None);

        Assert.Equal(first.Gar.Object?.ObjectGuid, second.Gar.Object?.ObjectGuid);
        Assert.Equal(GarMatchStatus.Exact, second.Gar.Status);
        Assert.Single(client.SearchRequests);
    }

    [Fact]
    public async Task GetByGuid_returns_mapped_object_and_throws_404_when_missing()
    {
        var guid = Guid.Parse(ChigorakHouseGuid);
        var client = new StubFiasClient
        {
            GuidHandler = requested =>
                requested == guid
                    ?
                    [
                        Item(42023943, ChigorakHouseGuid, 10,
                            "Воронежская область, Борисоглебский район, село Чигорак, улица Центральная, дом 3",
                            hierarchy: [Hierarchy(629541, "44444444-4444-4444-4444-444444444444", 8, "улица Центральная")]),
                    ]
                    : [],
        };
        var service = CreateService(client);

        var found = await service.GetByGuidAsync(guid, CancellationToken.None);
        Assert.Equal(guid, found.ObjectGuid);
        Assert.Equal(GarObjectLevel.House, found.Level);
        Assert.Single(found.Hierarchy);

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            service.GetByGuidAsync(Guid.NewGuid(), CancellationToken.None));
        Assert.Equal(404, exception.StatusCode);
        Assert.Equal("GAR_OBJECT_NOT_FOUND", exception.Code);
    }

    private static FiasAddressService CreateService(
        StubFiasClient client,
        Action<FiasOptions>? configureOptions = null)
    {
        var options = new FiasOptions
        {
            AddressType = 1,
            MatchCacheMinutes = 0,
            MaxCandidates = 5,
        };
        configureOptions?.Invoke(options);

        return new FiasAddressService(
            new AddressNormalizer(),
            client,
            Options.Create(options),
            new MemoryCache(new MemoryCacheOptions()),
            NullLogger<FiasAddressService>.Instance);
    }

    private static FiasAddressItem Item(
        long objectId,
        string objectGuid,
        int level,
        string fullName,
        bool isActive = true,
        string? postalCode = null,
        string? cadastralNumber = null,
        FiasHierarchyItem[]? hierarchy = null) => new()
        {
            ObjectId = objectId,
            ObjectGuid = Guid.Parse(objectGuid),
            ObjectLevelId = level,
            IsActive = isActive,
            FullName = fullName,
            AddressDetails = postalCode is null && cadastralNumber is null
                ? null
                : new FiasAddressDetails
                {
                    PostalCode = postalCode,
                    CadastralNumber = cadastralNumber,
                },
            Hierarchy = hierarchy?.ToList(),
        };

    private static FiasHierarchyItem Hierarchy(
        long objectId,
        string objectGuid,
        int level,
        string fullName) => new()
        {
            ObjectId = objectId,
            ObjectGuid = Guid.Parse(objectGuid),
            ObjectLevelId = level,
            FullName = fullName,
            FullNameShort = fullName,
            ObjectType = level == 10 ? "house" : "address_object",
        };
}
