namespace DayFragrancias.Infrastructure.Catalog;

/// <summary>
/// Turns the text of the "Imagem frasco"/"Imagem caixa" cells into a browser address: app paths ("~/...") and web links are used as is,
/// file names point to the uploaded photos and, as a fallback, to the sample images in wwwroot/images/perfumes.
/// </summary>
public sealed class CatalogImageResolver(CatalogPhotoLibrary photos, IWebHostEnvironment environment)
{
    private const string SampleImagesPath = "~/images/perfumes/";

    /// <summary>Address of the image, or null when the cell is empty or the file was not found.</summary>
    public string? Resolve(string? cell)
    {
        var value = cell?.Trim() ?? string.Empty;
        if (value.Length == 0)
        {
            return null;
        }

        if (value.StartsWith("~/", StringComparison.Ordinal) || value.StartsWith('/'))
        {
            return value.StartsWith('/') ? "~" + value : value;
        }

        if (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
        {
            return value;
        }

        return photos.FindUrl(value) ?? FindSampleImage(value);
    }

    public static bool IsWebLink(string? cell) =>
        Uri.TryCreate(cell?.Trim(), UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";

    private string? FindSampleImage(string fileName)
    {
        if (fileName.Contains('/') || fileName.Contains('\\') || fileName.Contains(".."))
        {
            return null;
        }

        var physicalPath = Path.Combine(environment.WebRootPath ?? string.Empty, "images", "perfumes", fileName);
        return File.Exists(physicalPath) ? SampleImagesPath + fileName : null;
    }
}
