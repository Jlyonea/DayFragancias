namespace DayFragrancias.Infrastructure.Catalog;

/// <summary>Downloads the published catalog and the photo list once, when the app starts.</summary>
public sealed class CatalogStartupSync(CatalogPublisher publisher) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => publisher.SyncFromStoreAsync(stoppingToken);
}
