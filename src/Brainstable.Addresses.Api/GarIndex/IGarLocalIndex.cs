using Brainstable.Addresses.Contracts;

namespace Brainstable.Addresses.GarIndex;

/// <summary>Локальный SQLite-индекс объектов ГАР и журнал их изменений.</summary>
public interface IGarLocalIndex
{
    Task UpsertAsync(GarAddressObject garObject, string source, CancellationToken cancellationToken);

    Task UpsertManyAsync(
        IEnumerable<GarAddressObject> garObjects,
        string source,
        CancellationToken cancellationToken);

    Task<GarAddressObject?> GetObjectAsync(Guid objectGuid, CancellationToken cancellationToken);

    Task<GarIndexChangesResponse> GetChangesAsync(int limit, CancellationToken cancellationToken);

    Task<GarIndexStatusResponse> GetStatusAsync(CancellationToken cancellationToken);

    Task<GarIndexRefreshResponse> RefreshAsync(CancellationToken cancellationToken);
}
