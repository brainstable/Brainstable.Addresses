namespace Brainstable.Addresses.Fias;

internal interface IFiasClient
{
    Task<IReadOnlyList<FiasAddressItem>> SearchAddressItemsAsync(
        string searchString,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<FiasAddressItem>> GetAddressItemsByGuidAsync(
        Guid objectGuid,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<FiasHintItem>> GetAddressHintsAsync(
        string searchString,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<FiasAddressItem>> GetAddressItemsAsync(
        FiasAddressFilter filter,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<FiasAddressItem>> GetAddressItemsByCadastralNumberAsync(
        string cadastralNumber,
        CancellationToken cancellationToken);

    Task<bool> IsDescendantAsync(
        long ancestorId,
        long descendantId,
        CancellationToken cancellationToken);

    Task<bool> HasDescendantsAsync(
        long parentId,
        int upToLevel,
        CancellationToken cancellationToken);
}
