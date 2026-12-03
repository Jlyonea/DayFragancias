namespace DayFragrancias.Infrastructure.Catalog.Storage;

public sealed record StoredFile(string Name, long Size, DateTimeOffset UpdatedAt);

/// <summary>Failure talking to the catalog store; the message is shown to the seller as is.</summary>
public sealed class CatalogStoreException(string message, Exception? innerException = null) : Exception(message, innerException);

/// <summary>Where the published catalog and the photos live. Paths use '/' and are built by the callers from validated names.</summary>
public interface ICatalogFileStore
{
    /// <summary>Name shown in /admin (e.g. "Supabase Storage").</summary>
    string DisplayName { get; }

    /// <summary>File content, or null when the file does not exist.</summary>
    Task<byte[]?> ReadAsync(string path, CancellationToken cancellationToken);

    /// <summary>Creates or replaces the file.</summary>
    Task WriteAsync(string path, byte[] content, string contentType, CancellationToken cancellationToken);

    Task DeleteAsync(string path, CancellationToken cancellationToken);

    /// <summary>Files directly inside the folder, with the name relative to the folder.</summary>
    Task<IReadOnlyList<StoredFile>> ListAsync(string folder, CancellationToken cancellationToken);

    /// <summary>Address the browser uses to load the file ("~/..." app-relative or absolute).</summary>
    string GetPublicUrl(string path);
}
