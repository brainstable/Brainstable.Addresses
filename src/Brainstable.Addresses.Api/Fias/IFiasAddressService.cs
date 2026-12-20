using Brainstable.Addresses.Contracts;

namespace Brainstable.Addresses.Fias;

public interface IFiasAddressService
{
    Task<GarMatchResponse> MatchAsync(
        string address,
        bool includeInactive,
        CancellationToken cancellationToken);

    Task<GarAddressObject> GetByGuidAsync(Guid objectGuid, CancellationToken cancellationToken);

    Task<GarHintsResponse> GetHintsAsync(string query, CancellationToken cancellationToken);

    Task<GarItemsResponse> GetItemsAsync(GarItemsRequest request, CancellationToken cancellationToken);

    Task<GarCadastralLookupResponse> GetByCadastralNumberAsync(
        string cadastralNumber,
        CancellationToken cancellationToken);

    Task<GarDescendantCheckResponse> IsDescendantAsync(
        long ancestorId,
        long descendantId,
        CancellationToken cancellationToken);

    Task<GarHasDescendantsResponse> HasDescendantsAsync(
        long parentId,
        int upToLevel,
        CancellationToken cancellationToken);
}
