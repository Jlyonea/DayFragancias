namespace DayFragrancias.Infrastructure.Catalog;

public sealed record CatalogSyncResult(
    bool Succeeded,
    DateTimeOffset FinishedAt,
    int PerfumeCount,
    IReadOnlyList<string> Warnings,
    string? Error);

/// <summary>Keeps the outcome of the latest spreadsheet sync so the seller hub can show it.</summary>
public sealed class CatalogSyncStatus
{
    private CatalogSyncResult? _last;
    private CatalogSyncResult? _lastSuccess;

    public CatalogSyncResult? Last => Volatile.Read(ref _last);

    public CatalogSyncResult? LastSuccess => Volatile.Read(ref _lastSuccess);

    public void Report(CatalogSyncResult result)
    {
        Volatile.Write(ref _last, result);
        if (result.Succeeded)
        {
            Volatile.Write(ref _lastSuccess, result);
        }
    }
}
