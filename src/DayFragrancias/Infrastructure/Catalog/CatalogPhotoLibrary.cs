using System.Text;
using System.Text.Json;
using DayFragrancias.Application.Dtos;
using DayFragrancias.Infrastructure.Catalog.Storage;
using DayFragrancias.Models;
using DayFragrancias.Services;

namespace DayFragrancias.Infrastructure.Catalog;

public enum PhotoSlot
{
    Bottle,
    Box
}

/// <summary>Photo chosen for a perfume in /admin/catalogo/fotos; it wins over the file name typed in the spreadsheet.</summary>
public sealed record PhotoLink(string Photo, int PerfumeId, PhotoSlot Slot);

/// <summary>
/// Photos uploaded in /admin/catalogo/fotos. A photo is tied to a perfume either by a link chosen on that page or by the file name
/// typed in the spreadsheet, matched ignoring case, accents and spaces ("Sauvage Dior.JPG" = "sauvage-dior.jpg"); when the extension
/// differs but only one photo has that name, it is used too.
/// </summary>
public sealed class CatalogPhotoLibrary(ICatalogFileStore store, ILogger<CatalogPhotoLibrary> logger)
{
    public const string Folder = "photos";
    private const string LinksPath = "catalog/photo-links.json";

    private static readonly Dictionary<string, string> ContentTypes = new(StringComparer.Ordinal)
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp"
    };

    private readonly SemaphoreSlim _gate = new(1, 1);
    private Dictionary<string, StoredFile> _photos = new(StringComparer.Ordinal);
    private Dictionary<string, PhotoLink> _links = new(StringComparer.Ordinal);
    private int _version;

    /// <summary>Changes whenever a photo or a link is added, replaced or removed, so the catalog can resolve the image addresses again.</summary>
    public int Version => Volatile.Read(ref _version);

    public string? LoadError { get; private set; }

    public IReadOnlyList<StoredFile> GetAll() =>
        Volatile.Read(ref _photos).Values.OrderBy(photo => photo.Name, StringComparer.Ordinal).ToList();

    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var files = await store.ListAsync(Folder, cancellationToken);
            var photos = new Dictionary<string, StoredFile>(StringComparer.Ordinal);
            foreach (var file in files.Where(file => ContentTypes.ContainsKey(Path.GetExtension(file.Name).ToLowerInvariant())))
            {
                photos[file.Name] = file;
            }

            var links = await ReadLinksAsync(cancellationToken);
            Volatile.Write(ref _photos, photos);
            Volatile.Write(ref _links, links);
            LoadError = null;
            Interlocked.Increment(ref _version);
        }
        catch (CatalogStoreException exception)
        {
            LoadError = exception.Message;
            logger.LogWarning(exception, "Could not list the catalog photos.");
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Name of the uploaded photo that matches the spreadsheet cell, or null.</summary>
    public string? FindFileName(string? cell)
    {
        var key = NormalizeName(cell);
        if (key.Length == 0)
        {
            return null;
        }

        var photos = Volatile.Read(ref _photos);
        if (photos.ContainsKey(key))
        {
            return key;
        }

        var stem = Path.GetFileNameWithoutExtension(key);
        var matches = photos.Keys.Where(name => Path.GetFileNameWithoutExtension(name) == stem).Take(2).ToList();
        return matches.Count == 1 ? matches[0] : null;
    }

    /// <summary>Browser address of the photo named in the cell (with a version so a replaced photo is not served from cache), or null.</summary>
    public string? FindUrl(string? cell)
    {
        var name = FindFileName(cell);
        if (name is null || !Volatile.Read(ref _photos).TryGetValue(name, out var photo))
        {
            return null;
        }

        return $"{GetUrl(photo.Name)}?v={photo.UpdatedAt.ToUnixTimeSeconds()}";
    }

    public string GetUrl(string name) => store.GetPublicUrl($"{Folder}/{name}");

    public PhotoLink? GetLink(string photoName) =>
        Volatile.Read(ref _links).TryGetValue(photoName, out var link) ? link : null;

    /// <summary>Name of the photo linked to the perfume, or null (links to photos that no longer exist are ignored).</summary>
    public string? FindLinkedPhoto(int perfumeId, PhotoSlot slot)
    {
        var photos = Volatile.Read(ref _photos);
        return Volatile.Read(ref _links).Values
            .FirstOrDefault(link => link.PerfumeId == perfumeId && link.Slot == slot && photos.ContainsKey(link.Photo))?.Photo;
    }

    public string? FindLinkedUrl(int perfumeId, PhotoSlot slot) =>
        FindLinkedPhoto(perfumeId, slot) is { } name ? FindUrl(name) : null;

    /// <summary>
    /// Replaces the links of the given photos (a photo missing from <paramref name="links"/> loses its link). A perfume keeps one photo
    /// per slot, so another photo linked to the same perfume and slot is unlinked; returns those photos.
    /// </summary>
    public async Task<IReadOnlyList<PhotoLink>> SaveLinksAsync(IReadOnlyCollection<string> photoNames, IReadOnlyList<PhotoLink> links, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var updated = new Dictionary<string, PhotoLink>(Volatile.Read(ref _links), StringComparer.Ordinal);
            foreach (var name in photoNames)
            {
                updated.Remove(name);
            }

            var unlinked = new List<PhotoLink>();
            foreach (var link in links)
            {
                foreach (var taken in updated.Values.Where(other => other.PerfumeId == link.PerfumeId && other.Slot == link.Slot).ToList())
                {
                    updated.Remove(taken.Photo);
                    unlinked.Add(taken);
                }

                updated[link.Photo] = link;
            }

            await WriteLinksAsync(updated, cancellationToken);
            return unlinked;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Validates and stores the photo under its normalized name, replacing a photo with the same name. Returns the stored name.</summary>
    public async Task<string> UploadAsync(string fileName, byte[] content, CancellationToken cancellationToken)
    {
        var name = NormalizeName(fileName);
        var extension = Path.GetExtension(name);
        if (Path.GetFileNameWithoutExtension(name).Length == 0 || !ContentTypes.TryGetValue(extension, out var contentType))
        {
            throw new CatalogStoreException("Formato inválido. Use JPG, PNG ou WEBP.");
        }

        using (var stream = new MemoryStream(content, writable: false))
        {
            var error = await ImageFileValidator.ValidateAsync(new ImageUpload(stream, name, content.Length), cancellationToken);
            if (error is not null)
            {
                throw new CatalogStoreException(error);
            }
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            await store.WriteAsync($"{Folder}/{name}", content, contentType, cancellationToken);
            var photos = new Dictionary<string, StoredFile>(Volatile.Read(ref _photos), StringComparer.Ordinal)
            {
                [name] = new StoredFile(name, content.Length, DateTimeOffset.UtcNow)
            };
            Volatile.Write(ref _photos, photos);
            Interlocked.Increment(ref _version);
            return name;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Removes an uploaded photo; returns false when no photo has that name.</summary>
    public async Task<bool> DeleteAsync(string name, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!Volatile.Read(ref _photos).ContainsKey(name))
            {
                return false;
            }

            await store.DeleteAsync($"{Folder}/{name}", cancellationToken);
            var photos = new Dictionary<string, StoredFile>(Volatile.Read(ref _photos), StringComparer.Ordinal);
            photos.Remove(name);
            Volatile.Write(ref _photos, photos);

            var links = Volatile.Read(ref _links);
            if (links.ContainsKey(name))
            {
                var remaining = new Dictionary<string, PhotoLink>(links, StringComparer.Ordinal);
                remaining.Remove(name);
                await WriteLinksAsync(remaining, cancellationToken);
            }

            Interlocked.Increment(ref _version);
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<Dictionary<string, PhotoLink>> ReadLinksAsync(CancellationToken cancellationToken)
    {
        var links = new Dictionary<string, PhotoLink>(StringComparer.Ordinal);
        var content = await store.ReadAsync(LinksPath, cancellationToken);
        if (content is null)
        {
            return links;
        }

        try
        {
            foreach (var link in JsonSerializer.Deserialize<List<PhotoLink>>(content, CatalogJson.Options) ?? [])
            {
                if (!string.IsNullOrWhiteSpace(link.Photo) && link.PerfumeId > 0)
                {
                    links[link.Photo] = link;
                }
            }
        }
        catch (JsonException exception)
        {
            logger.LogError(exception, "The photo links file is corrupted; photos are shown by the spreadsheet names only.");
        }

        return links;
    }

    /// <summary>Caller holds the gate.</summary>
    private async Task WriteLinksAsync(Dictionary<string, PhotoLink> links, CancellationToken cancellationToken)
    {
        var ordered = links.Values.OrderBy(link => link.Photo, StringComparer.Ordinal).ToList();
        await store.WriteAsync(LinksPath, JsonSerializer.SerializeToUtf8Bytes(ordered, CatalogJson.Options), "application/json", cancellationToken);
        Volatile.Write(ref _links, links);
        Interlocked.Increment(ref _version);
    }

    /// <summary>Lower case, no accents, spaces as "-", only letters, digits, ".", "-" and "_" (also strips any folder in front of the name).</summary>
    public static string NormalizeName(string? value)
    {
        var fileName = (value ?? string.Empty).Trim().Replace('\\', '/');
        fileName = fileName[(fileName.LastIndexOf('/') + 1)..];

        var builder = new StringBuilder(fileName.Length);
        foreach (var character in PerfumeProfile.Normalize(fileName))
        {
            if (character is >= 'a' and <= 'z' or >= '0' and <= '9' or '.' or '_' or '-')
            {
                builder.Append(character);
            }
            else if (char.IsWhiteSpace(character) && builder.Length > 0 && builder[^1] != '-')
            {
                builder.Append('-');
            }
        }

        return builder.ToString().Trim('-', '.');
    }
}
