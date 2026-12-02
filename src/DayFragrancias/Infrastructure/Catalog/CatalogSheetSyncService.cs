using Microsoft.Extensions.Options;

namespace DayFragrancias.Infrastructure.Catalog;

/// <summary>Syncs the spreadsheet at startup and then every Catalog:Sheet:RefreshMinutes while the links are configured.</summary>
public sealed class CatalogSheetSyncService(
    GoogleSheetCatalogSync sync,
    IOptionsMonitor<CatalogSheetOptions> options,
    ILogger<CatalogSheetSyncService> logger) : BackgroundService
{
    private const int MinimumRefreshMinutes = 1;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            if (sync.IsConfigured)
            {
                try
                {
                    await sync.SyncAsync(stoppingToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogError(exception, "Unexpected error while syncing the catalog spreadsheet.");
                }
            }

            var minutes = Math.Max(MinimumRefreshMinutes, options.CurrentValue.RefreshMinutes);
            try
            {
                await Task.Delay(TimeSpan.FromMinutes(minutes), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
