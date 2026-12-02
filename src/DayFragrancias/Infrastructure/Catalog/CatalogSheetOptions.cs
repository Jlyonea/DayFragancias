namespace DayFragrancias.Infrastructure.Catalog;

/// <summary>
/// Spreadsheet source for the catalog (section Catalog:Sheet): a local .xlsx file (LocalPath, takes precedence) or the Google Sheets links.
/// While neither is set, Data/perfumes.json is used.
/// </summary>
public sealed class CatalogSheetOptions
{
    public const string SectionName = "Catalog:Sheet";

    public const string ImagesRequestPath = "/catalog-images";

    /// <summary>Link of the "Perfumes" tab (browser link with #gid=..., or a published CSV link).</summary>
    public string? PerfumesUrl { get; set; }

    /// <summary>Link of the "Tamanhos" tab (browser link with #gid=..., or a published CSV link).</summary>
    public string? SizesUrl { get; set; }

    /// <summary>Local .xlsx file with the "Perfumes" and "Tamanhos" tabs (absolute or relative to the content root). Used instead of the links when set.</summary>
    public string? LocalPath { get; set; }

    public int RefreshMinutes { get; set; } = 10;

    public bool UsesLocalFile => !string.IsNullOrWhiteSpace(LocalPath);

    public bool IsConfigured => UsesLocalFile || (!string.IsNullOrWhiteSpace(PerfumesUrl) && !string.IsNullOrWhiteSpace(SizesUrl));

    public string GetLocalFilePath(string contentRootPath) => Path.GetFullPath(Path.Combine(contentRootPath, LocalPath!.Trim()));

    public static string GetCacheDirectory(string contentRootPath) => Path.Combine(contentRootPath, "Data", "sheet-cache");

    public static string GetCacheFilePath(string contentRootPath) => Path.Combine(GetCacheDirectory(contentRootPath), "perfumes.json");

    public static string GetImagesDirectory(string contentRootPath) => Path.Combine(GetCacheDirectory(contentRootPath), "images");
}
