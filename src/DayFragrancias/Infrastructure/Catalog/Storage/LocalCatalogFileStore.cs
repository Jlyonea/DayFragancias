namespace DayFragrancias.Infrastructure.Catalog.Storage;

/// <summary>Keeps the published catalog and the photos in a local folder (development, or hosts with a persistent disk).</summary>
public sealed class LocalCatalogFileStore : ICatalogFileStore
{
    private readonly string _root;

    public LocalCatalogFileStore(string rootDirectory)
    {
        _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootDirectory));
        Directory.CreateDirectory(_root);
    }

    public string DisplayName => "pasta local do servidor";

    public string RootDirectory => _root;

    public async Task<byte[]?> ReadAsync(string path, CancellationToken cancellationToken)
    {
        var file = Resolve(path);
        try
        {
            return File.Exists(file) ? await File.ReadAllBytesAsync(file, cancellationToken) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new CatalogStoreException($"Não foi possível ler {path}: {exception.Message}", exception);
        }
    }

    public async Task WriteAsync(string path, byte[] content, string contentType, CancellationToken cancellationToken)
    {
        var file = Resolve(path);
        var temporary = file + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            await File.WriteAllBytesAsync(temporary, content, cancellationToken);
            File.Move(temporary, file, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new CatalogStoreException($"Não foi possível gravar {path}: {exception.Message}", exception);
        }
    }

    public Task DeleteAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            File.Delete(Resolve(path));
            return Task.CompletedTask;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new CatalogStoreException($"Não foi possível excluir {path}: {exception.Message}", exception);
        }
    }

    public Task<IReadOnlyList<StoredFile>> ListAsync(string folder, CancellationToken cancellationToken)
    {
        var directory = Resolve(folder);
        IReadOnlyList<StoredFile> files = Directory.Exists(directory)
            ? new DirectoryInfo(directory).EnumerateFiles()
                .Where(file => !file.Name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                .Select(file => new StoredFile(file.Name, file.Length, file.LastWriteTimeUtc))
                .ToList()
            : [];
        return Task.FromResult(files);
    }

    /// <summary>Only photos are public; they are served from <see cref="CatalogOptions.LocalPhotosRequestPath"/>.</summary>
    public string GetPublicUrl(string path)
    {
        var prefix = CatalogPhotoLibrary.Folder + "/";
        if (!path.StartsWith(prefix, StringComparison.Ordinal))
        {
            throw new ArgumentException("Only photos have a public address.", nameof(path));
        }

        return $"~{CatalogOptions.LocalPhotosRequestPath}/{Uri.EscapeDataString(path[prefix.Length..])}";
    }

    private string Resolve(string path)
    {
        var full = Path.GetFullPath(Path.Combine(_root, path.Replace('/', Path.DirectorySeparatorChar)));
        if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("The path must stay inside the store folder.", nameof(path));
        }

        return full;
    }
}
