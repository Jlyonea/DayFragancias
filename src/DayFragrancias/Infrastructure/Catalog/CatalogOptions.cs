namespace DayFragrancias.Infrastructure.Catalog;

/// <summary>Catalog publishing settings (section Catalog): where the published spreadsheet data and the photos are kept.</summary>
public sealed class CatalogOptions
{
    public const string SectionName = "Catalog";

    /// <summary>Request path of the photos kept by the local store.</summary>
    public const string LocalPhotosRequestPath = "/catalog-images";

    /// <summary>
    /// Writable folder (absolute or relative to the content root) for the local copy of the published catalog, the uploads waiting
    /// for confirmation and, with the local store, the published files and photos.
    /// </summary>
    public string DataDirectory { get; set; } = "Data/catalog";

    public CatalogStorageOptions Storage { get; set; } = new();

    public string GetDataDirectory(string contentRootPath) => Path.GetFullPath(Path.Combine(contentRootPath, DataDirectory.Trim()));

    /// <summary>Local copy of the published catalog read by the store pages.</summary>
    public string GetPublishedCopyPath(string contentRootPath) => Path.Combine(GetDataDirectory(contentRootPath), "cache", "current.json");

    /// <summary>Spreadsheets read but not yet published.</summary>
    public string GetPendingDirectory(string contentRootPath) => Path.Combine(GetDataDirectory(contentRootPath), "pending");

    /// <summary>Root of the local store (published catalog and photos) when Provider is Local.</summary>
    public string GetLocalStoreDirectory(string contentRootPath) => Path.Combine(GetDataDirectory(contentRootPath), "store");
}

public sealed class CatalogStorageOptions
{
    public const string LocalProvider = "Local";
    public const string SupabaseProvider = "Supabase";

    /// <summary>"Local" (files under DataDirectory/store) or "Supabase" (Supabase Storage bucket).</summary>
    public string Provider { get; set; } = LocalProvider;

    /// <summary>Project URL, e.g. https://abcdefgh.supabase.co.</summary>
    public string? SupabaseUrl { get; set; }

    /// <summary>Public bucket that holds the published catalog and the photos.</summary>
    public string SupabaseBucket { get; set; } = "catalogo";

    /// <summary>Secret (service role) key. Keep it in user-secrets or in the host settings, never in appsettings.json.</summary>
    public string? SupabaseSecretKey { get; set; }

    public bool UsesSupabase => string.Equals(Provider?.Trim(), SupabaseProvider, StringComparison.OrdinalIgnoreCase);

    /// <summary>Returns the configuration problem in plain words, or null when the settings are usable.</summary>
    public string? Validate()
    {
        if (!UsesSupabase)
        {
            return string.Equals(Provider?.Trim(), LocalProvider, StringComparison.OrdinalIgnoreCase)
                ? null
                : $"Catalog:Storage:Provider deve ser \"{LocalProvider}\" ou \"{SupabaseProvider}\".";
        }

        if (!Uri.TryCreate(SupabaseUrl?.Trim(), UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps)
        {
            return "Catalog:Storage:SupabaseUrl deve ser o endereço https do projeto Supabase.";
        }

        if (string.IsNullOrWhiteSpace(SupabaseBucket))
        {
            return "Catalog:Storage:SupabaseBucket não foi informado.";
        }

        return string.IsNullOrWhiteSpace(SupabaseSecretKey) ? "Catalog:Storage:SupabaseSecretKey não foi informada." : null;
    }
}
