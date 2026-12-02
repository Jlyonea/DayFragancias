using DayFragrancias.Infrastructure.Catalog;

namespace DayFragrancias.Models;

/// <summary>Seller hub home: collection choices plus the spreadsheet sync status.</summary>
public sealed class SellerHomeViewModel
{
    public bool IsSheetConfigured { get; init; }

    public bool UsesLocalFile { get; init; }

    public int RefreshMinutes { get; init; }

    public int PerfumeCount { get; init; }

    public CatalogSyncResult? LastSync { get; init; }

    public CatalogSyncResult? LastSuccessfulSync { get; init; }
}
