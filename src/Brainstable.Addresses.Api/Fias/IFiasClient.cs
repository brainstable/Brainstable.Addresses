namespace Brainstable.Addresses.Fias;

internal interface IFiasClient
{
    Task<IReadOnlyList<FiasAddressItem>> SearchAddressItemsAsync(
        string searchString,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<FiasAddressItem>> GetAddressItemsByGuidAsync(
        Guid objectGuid,
        CancellationToken cancellationToken);
}
