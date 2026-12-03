namespace DayFragrancias.Models;

/// <summary>Seller hub home: collection choices plus a summary of the published catalog.</summary>
public sealed class SellerHomeViewModel
{
    public int PerfumeCount { get; init; }

    /// <summary>Null while the site still shows the sample data (nothing published yet).</summary>
    public DateTimeOffset? PublishedAt { get; init; }

    public string? StoreError { get; init; }
}
