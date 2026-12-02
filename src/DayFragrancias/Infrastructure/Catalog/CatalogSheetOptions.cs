namespace DayFragrancias.Infrastructure.Catalog;

/// <summary>Google Sheets source for the catalog (section Catalog:Sheet). While the URLs are empty, Data/perfumes.json is used.</summary>
public sealed class CatalogSheetOptions
{
    public const string SectionName = "Catalog:Sheet";

    public const string ImagesRequestPath = "/catalog-images";

    /// <summary>Link of the "Perfumes" tab (browser link with #gid=..., or a published CSV link).</summary>
    public string? PerfumesUrl { get; set; }

    /// <summary>Link of the "Tamanhos" tab (browser link with #gid=..., or a published CSV link).</summary>
    public string? SizesUrl { get; set; }

    public int RefreshMinutes { get; set; } = 10;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(PerfumesUrl) && !string.IsNullOrWhiteSpace(SizesUrl);

    public static string GetCacheDirectory(string contentRootPath) => Path.Combine(contentRootPath, "Data", "sheet-cache");

    public static string GetCacheFilePath(string contentRootPath) => Path.Combine(GetCacheDirectory(contentRootPath), "perfumes.json");

    public static string GetImagesDirectory(string contentRootPath) => Path.Combine(GetCacheDirectory(contentRootPath), "images");
}
