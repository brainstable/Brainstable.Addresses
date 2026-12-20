using Microsoft.Extensions.Options;

namespace Brainstable.Addresses.GarIndex;

/// <summary>Периодически обновляет объекты локального индекса через официальный API ФИАС.</summary>
internal sealed class GarIndexRefreshService(
    IGarLocalIndex index,
    IOptions<GarIndexOptions> options,
    ILogger<GarIndexRefreshService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Enabled || settings.RefreshIntervalMinutes <= 0)
        {
            return;
        }

        var interval = TimeSpan.FromMinutes(settings.RefreshIntervalMinutes);
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(interval, stoppingToken);
                try
                {
                    var result = await index.RefreshAsync(stoppingToken);
                    logger.LogInformation(
                        "Локальный индекс ГАР обновлён: проверено {Checked}, обновлено {Updated}, " +
                        "архивировано {Archived}, реактивировано {Reactivated}, ошибок {Failed}.",
                        result.Checked,
                        result.Updated,
                        result.Archived,
                        result.Reactivated,
                        result.Failed);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception exception)
                {
                    logger.LogError(exception, "Ошибка фонового обновления локального индекса ГАР.");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Штатная остановка приложения.
        }
    }
}
