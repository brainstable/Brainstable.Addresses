using Brainstable.Addresses.Contracts;

namespace Brainstable.Addresses.Fias;

public interface IFiasAddressService
{
    Task<GarMatchResponse> MatchAsync(
        string address,
        bool includeInactive,
        CancellationToken cancellationToken);

    Task<GarAddressObject> GetByGuidAsync(Guid objectGuid, CancellationToken cancellationToken);
}
