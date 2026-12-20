using Brainstable.Addresses.Contracts;

namespace Brainstable.Addresses.WeatherStations;

/// <summary>Встроенный справочник метеостанций по WMO/SYNOP-идентификатору.</summary>
public interface IWeatherStationCatalog
{
    Task<WeatherStationLookupResponse> LookupByWmoIdAsync(
        string wmoId,
        CancellationToken cancellationToken);

    Task<WeatherStationStatusResponse> GetStatusAsync(CancellationToken cancellationToken);
}
