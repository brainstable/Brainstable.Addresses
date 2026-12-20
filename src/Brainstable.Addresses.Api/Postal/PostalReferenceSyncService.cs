using Microsoft.Extensions.Options;

namespace Brainstable.Addresses.Postal;

/// <summary>Загружает справочник Почты России при старте и периодически обновляет его.</summary>
internal sealed class PostalReferenceSyncService(
    IPostalReferenceService service,
    IOptions<PostalReferenceOptions> options,
    ILogger<PostalReferenceSyncService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            return;
        }

        if (settings.RefreshOnStartup)
        {
            await TryRefreshAsync(stoppingToken);
        }

        if (settings.RefreshIntervalMinutes <= 0)
        {
            return;
        }

        var interval = TimeSpan.FromMinutes(settings.RefreshIntervalMinutes);
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(interval, stoppingToken);
                await TryRefreshAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Штатная остановка приложения.
        }
    }

    private async Task TryRefreshAsync(CancellationToken stoppingToken)
    {
        try
        {
            var status = await service.RefreshAsync(stoppingToken);
            if (status.LastRefreshSucceeded == true)
            {
                logger.LogInformation(
                    "Справочник Почты России обновлён: {RecordCount} записей.",
                    status.RecordCount);
            }
            else
            {
                logger.LogWarning(
                    "Справочник Почты России не обновлён: {Error}",
                    status.LastRefreshError ?? "неизвестная ошибка");
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Ошибка фонового обновления справочника Почты России.");
        }
    }
}
