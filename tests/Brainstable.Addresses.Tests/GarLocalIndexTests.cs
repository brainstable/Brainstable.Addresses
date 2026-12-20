using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Fias;
using Brainstable.Addresses.GarIndex;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Brainstable.Addresses.Tests;

public sealed class GarLocalIndexTests : IDisposable
{
    private readonly string _dataDirectory = Path.Combine(
        AppContext.BaseDirectory,
        "test-data",
        Guid.NewGuid().ToString("N"));

    public GarLocalIndexTests()
    {
        Directory.CreateDirectory(_dataDirectory);
    }

    [Fact]
    public async Task Upsert_records_discovered_once_and_stores_payload_for_offline_lookup()
    {
        var guid = Guid.Parse("cb983f95-4865-4320-bba0-ab6edc396ba5");
        var garObject = CreateObject(guid, fullName: "город Москва, улица Тверская, дом 7");
        using var index = CreateIndex();

        await index.UpsertAsync(garObject, "match", CancellationToken.None);
        await index.UpsertAsync(garObject, "match", CancellationToken.None);

        var status = await index.GetStatusAsync(CancellationToken.None);
        Assert.True(status.Enabled);
        Assert.Equal(1, status.IndexedObjects);
        Assert.Equal(1, status.ChangeCount);
        Assert.Null(status.LastRefreshAt);
        var change = Assert.Single((await index.GetChangesAsync(50, CancellationToken.None)).Items);
        Assert.Equal(GarIndexChangeType.Discovered, change.ChangeType);
        Assert.Equal(guid, change.ObjectGuid);
        Assert.Equal(["object"], change.ChangedFields);
        Assert.Equal("match", change.Source);
        Assert.True(change.IsActive);

        var stored = await index.GetObjectAsync(guid, CancellationToken.None);
        Assert.NotNull(stored);
        Assert.Equal(garObject.FullName, stored.FullName);
        Assert.Equal(garObject.ObjectGuid, stored.ObjectGuid);
        Assert.Null(await index.GetObjectAsync(Guid.NewGuid(), CancellationToken.None));
    }

    [Fact]
    public async Task Upsert_tracks_updates_archiving_and_reactivation()
    {
        var guid = Guid.Parse("cb983f95-4865-4320-bba0-ab6edc396ba5");
        var original = CreateObject(guid, fullName: "город Москва, улица Тверская, дом 7");
        var renamed = original with { FullName = "город Москва, улица Тверская, дом 7А" };
        var archived = renamed with { IsActive = false };
        var reactivated = archived with { IsActive = true };
        using var index = CreateIndex();

        await index.UpsertAsync(original, "match", CancellationToken.None);
        await index.UpsertAsync(renamed, "refresh", CancellationToken.None);
        await index.UpsertAsync(archived, "refresh", CancellationToken.None);
        await index.UpsertAsync(reactivated, "refresh", CancellationToken.None);

        var changes = (await index.GetChangesAsync(50, CancellationToken.None)).Items;
        Assert.Equal(4, changes.Count);
        Assert.Equal(GarIndexChangeType.Reactivated, changes[0].ChangeType);
        Assert.Contains("isActive", changes[0].ChangedFields);
        Assert.Equal(GarIndexChangeType.Archived, changes[1].ChangeType);
        Assert.Equal(GarIndexChangeType.Updated, changes[2].ChangeType);
        Assert.Contains("fullName", changes[2].ChangedFields);
        Assert.Equal(GarIndexChangeType.Discovered, changes[3].ChangeType);

        var status = await index.GetStatusAsync(CancellationToken.None);
        Assert.Equal(1, status.IndexedObjects);
        Assert.Equal(4, status.ChangeCount);
        Assert.True((await index.GetObjectAsync(guid, CancellationToken.None))?.IsActive);
    }

    [Fact]
    public async Task Refresh_checks_indexed_objects_and_records_changed_fields()
    {
        var firstGuid = Guid.Parse("11111111-1111-4111-8111-111111111111");
        var secondGuid = Guid.Parse("22222222-2222-4222-8222-222222222222");
        var first = CreateObject(firstGuid, objectId: 1, fullName: "дом 1", postalCode: "125009");
        var second = CreateObject(secondGuid, objectId: 2, fullName: "дом 2", postalCode: "125010");
        var client = new StubFiasClient
        {
            GuidHandler = guid => guid == firstGuid
                ?
                [
                    FiasItem(first, postalCode: "125011"),
                ]
                :
                [
                    FiasItem(second),
                ],
        };
        using var index = CreateIndex(client);
        await index.UpsertManyAsync([first, second], "match", CancellationToken.None);

        var result = await index.RefreshAsync(CancellationToken.None);

        Assert.Equal(2, result.Checked);
        Assert.Equal(1, result.Updated);
        Assert.Equal(0, result.Archived);
        Assert.Equal(0, result.Reactivated);
        Assert.Equal(1, result.Unchanged);
        Assert.Equal(0, result.Failed);
        Assert.Null(result.Error);
        Assert.Equal([firstGuid, secondGuid], client.GuidRequests);

        var changes = (await index.GetChangesAsync(50, CancellationToken.None)).Items;
        Assert.Equal(3, changes.Count);
        var latest = changes[0];
        Assert.Equal(firstGuid, latest.ObjectGuid);
        Assert.Equal(GarIndexChangeType.Updated, latest.ChangeType);
        Assert.Contains("postalCode", latest.ChangedFields);
        Assert.Equal("refresh", latest.Source);

        var status = await index.GetStatusAsync(CancellationToken.None);
        Assert.Equal(2, status.IndexedObjects);
        Assert.Equal(3, status.ChangeCount);
        Assert.NotNull(status.LastRefreshAt);
        Assert.True(status.LastRefreshSucceeded);
        Assert.Null(status.LastRefreshError);
    }

    [Fact]
    public async Task Refresh_records_failure_when_official_api_does_not_return_object()
    {
        var guid = Guid.Parse("11111111-1111-4111-8111-111111111111");
        var client = new StubFiasClient { GuidHandler = _ => [] };
        using var index = CreateIndex(client);
        await index.UpsertAsync(CreateObject(guid), "match", CancellationToken.None);

        var result = await index.RefreshAsync(CancellationToken.None);

        Assert.Equal(1, result.Checked);
        Assert.Equal(1, result.Failed);
        Assert.Equal(0, result.Updated);
        Assert.NotNull(result.Error);
        Assert.Contains(guid.ToString("D"), result.Error);

        var status = await index.GetStatusAsync(CancellationToken.None);
        Assert.Equal(1, status.IndexedObjects);
        Assert.NotNull(status.LastRefreshAt);
        Assert.False(status.LastRefreshSucceeded);
        Assert.Contains(guid.ToString("D"), status.LastRefreshError);
        Assert.Single((await index.GetChangesAsync(50, CancellationToken.None)).Items);
    }

    [Fact]
    public async Task Index_persists_between_service_instances()
    {
        var guid = Guid.Parse("cb983f95-4865-4320-bba0-ab6edc396ba5");
        var garObject = CreateObject(guid);
        using (var firstInstance = CreateIndex())
        {
            await firstInstance.UpsertAsync(garObject, "match", CancellationToken.None);
        }

        using var secondInstance = CreateIndex();

        var stored = await secondInstance.GetObjectAsync(guid, CancellationToken.None);
        Assert.NotNull(stored);
        Assert.Equal(garObject.FullName, stored.FullName);
        var status = await secondInstance.GetStatusAsync(CancellationToken.None);
        Assert.Equal(1, status.IndexedObjects);
        Assert.Equal(1, status.ChangeCount);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dataDirectory, recursive: true);
        }
        catch (IOException)
        {
            // SQLite мог освободить файл не мгновенно.
        }
        catch (UnauthorizedAccessException)
        {
            // Очистка временного каталога не должна влиять на результат тестов.
        }
    }

    private GarLocalIndex CreateIndex(StubFiasClient? client = null)
    {
        var options = new GarIndexOptions
        {
            Enabled = true,
            DatabasePath = Path.Combine(_dataDirectory, "gar-index.db"),
            RefreshIntervalMinutes = 0,
            MaxObjectsPerRefresh = 10,
        };

        return new GarLocalIndex(
            client ?? new StubFiasClient(),
            Options.Create(options),
            NullLogger<GarLocalIndex>.Instance,
            TimeProvider.System,
            new TestHostEnvironment(_dataDirectory));
    }

    private static GarAddressObject CreateObject(
        Guid guid,
        int objectId = 57156938,
        string fullName = "город Москва, улица Тверская, дом 7",
        bool isActive = true,
        string? postalCode = "125009") => new()
        {
            ObjectId = objectId,
            ObjectGuid = guid,
            ObjectLevelId = 10,
            Level = GarObjectLevel.House,
            IsActive = isActive,
            FullName = fullName,
            PostalCode = postalCode,
            AddressDetails = postalCode is null
                ? null
                : new GarAddressDetails { PostalCode = postalCode },
        };

    private static FiasAddressItem FiasItem(GarAddressObject garObject, string? postalCode = null) => new()
    {
        ObjectId = garObject.ObjectId,
        ObjectGuid = garObject.ObjectGuid,
        ObjectLevelId = garObject.ObjectLevelId,
        IsActive = garObject.IsActive,
        FullName = garObject.FullName,
        RegionCode = garObject.RegionCode,
        AddressDetails = new FiasAddressDetails
        {
            PostalCode = postalCode ?? garObject.PostalCode,
        },
    };

    private sealed class TestHostEnvironment(string rootPath) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Testing";

        public string ApplicationName { get; set; } = "Brainstable.Addresses.Tests";

        public string ContentRootPath { get; set; } = rootPath;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
