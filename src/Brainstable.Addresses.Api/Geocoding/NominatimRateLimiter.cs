using Microsoft.Extensions.Options;

namespace Brainstable.Addresses.Geocoding;

/// <summary>
/// Пропускает запросы к Nominatim не чаще заданного интервала.
/// Публичный сервис разрешает не более одного запроса в секунду.
/// </summary>
public sealed class NominatimRateLimiter : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _interval;
    private DateTimeOffset _lastRequestAt = DateTimeOffset.MinValue;

    public NominatimRateLimiter(
        IOptions<GeocodingOptions> options,
        TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
        _interval = TimeSpan.FromMilliseconds(options.Value.MinRequestIntervalMilliseconds);
    }

    public async Task WaitAsync(CancellationToken cancellationToken)
    {
        if (_interval <= TimeSpan.Zero)
        {
            return;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var now = _timeProvider.GetUtcNow();
            var elapsed = now - _lastRequestAt;
            if (elapsed < _interval)
            {
                await Task.Delay(_interval - elapsed, _timeProvider, cancellationToken);
            }

            _lastRequestAt = _timeProvider.GetUtcNow();
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();
}
