using System.IO.Compression;
using System.Text.Json;
using Brainstable.Addresses.Contracts;

namespace Brainstable.Addresses.WeatherStations;

/// <summary>
/// Читает объединённый набор метеостанций из встроенного weather-stations.json.gz,
/// собранный из f2re/MeteoStantions, meteomaps.ru и ЕСИМО (РИХМИ-ВДЦ).
/// </summary>
internal sealed class WeatherStationCatalog : IWeatherStationCatalog
{
    private const string ResourceSuffix = "weather-stations.json.gz";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly Lazy<CatalogData> _data = new(Load);

    public Task<WeatherStationLookupResponse> LookupByWmoIdAsync(
        string wmoId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _data.Value.ByWmoId.TryGetValue(wmoId, out var stations);
        return Task.FromResult(new WeatherStationLookupResponse
        {
            WmoId = wmoId,
            Stations = stations ?? [],
        });
    }

    public Task<WeatherStationStatusResponse> GetStatusAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_data.Value.Status);
    }

    private static CatalogData Load()
    {
        var assembly = typeof(WeatherStationCatalog).Assembly;
        var resourceName = assembly
            .GetManifestResourceNames()
            .SingleOrDefault(name => name.EndsWith(ResourceSuffix, StringComparison.Ordinal));
        if (resourceName is null)
        {
            throw new InvalidOperationException(
                "В сборку не встроен файл weather-stations.json.gz.");
        }

        using var resource = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException("Не удалось открыть weather-stations.json.gz.");
        using var gzip = new GZipStream(resource, CompressionMode.Decompress);
        var stations = JsonSerializer.Deserialize<List<WeatherStation>>(gzip, JsonOptions) ?? [];
        var byWmoId = stations
            .GroupBy(station => station.WmoId, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.ToArray(),
                StringComparer.Ordinal);

        var status = new WeatherStationStatusResponse
        {
            StationCount = stations.Count,
            WithRussianNameCount = stations.Count(station =>
                !string.IsNullOrWhiteSpace(station.NameRu)),
            WithEnglishNameCount = stations.Count(station =>
                !string.IsNullOrWhiteSpace(station.NameEn)),
            WithElevationCount = stations.Count(station => station.ElevationMeters is not null),
            Sources = stations
                .Where(station => !string.IsNullOrWhiteSpace(station.Source))
                .GroupBy(station => GetSourceFamily(station.Source!), StringComparer.Ordinal)
                .Select(group => new WeatherStationSourceCount
                {
                    Source = group.Key,
                    Count = group.Count(),
                })
                .OrderByDescending(source => source.Count)
                .ThenBy(source => source.Source, StringComparer.Ordinal)
                .ToList(),
        };

        return new CatalogData(byWmoId, status);
    }

    private static string GetSourceFamily(string source)
    {
        if (source.Contains("f2re", StringComparison.OrdinalIgnoreCase))
        {
            return "f2re/MeteoStantions (GitHub)";
        }

        if (source.Contains("meteomaps.ru", StringComparison.OrdinalIgnoreCase))
        {
            return "meteomaps.ru";
        }

        if (source.Contains("esimo.ru", StringComparison.OrdinalIgnoreCase))
        {
            return "ЕСИМО / РИХМИ-ВДЦ";
        }

        return source;
    }

    private sealed record CatalogData(
        IReadOnlyDictionary<string, WeatherStation[]> ByWmoId,
        WeatherStationStatusResponse Status);
}
