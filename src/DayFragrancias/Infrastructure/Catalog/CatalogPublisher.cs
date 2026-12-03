using System.Globalization;
using System.Text.Json;
using DayFragrancias.Domain.Entities;
using DayFragrancias.Infrastructure.Catalog.Storage;
using Microsoft.Extensions.Options;

namespace DayFragrancias.Infrastructure.Catalog;

/// <summary>A spreadsheet that was read and is waiting for the seller to confirm the publication.</summary>
public sealed record CatalogDraft(string FileName, DateTimeOffset CreatedAt, List<string> Warnings, List<PerfumeRecord> Perfumes);

public enum CatalogChangeKind
{
    Added,
    Removed,
    Changed
}

public sealed record CatalogChange(CatalogChangeKind Kind, int Id, string Name, IReadOnlyList<string> Details);

public sealed record CatalogDraftResult(
    string? DraftId,
    CatalogDraft? Draft,
    IReadOnlyList<CatalogChange> Changes,
    int UnchangedCount,
    bool IsFirstPublication,
    IReadOnlyList<string> Warnings,
    string? Error);

public sealed record CatalogOperationResult(bool Succeeded, string Message);

/// <summary>
/// Publishes the uploaded spreadsheet: the reading is kept as a draft until confirmed, then becomes catalog/current.json in the store
/// (the replaced version goes to catalog/previous.json so it can be restored) and is copied locally for <see cref="JsonPerfumeCatalog"/>.
/// </summary>
public sealed class CatalogPublisher
{
    private const string CurrentPath = "catalog/current.json";
    private const string PreviousPath = "catalog/previous.json";
    private const string JsonContentType = "application/json";

    private static readonly TimeSpan DraftLifetime = TimeSpan.FromDays(1);
    private static readonly CultureInfo Brazil = CultureInfo.GetCultureInfo("pt-BR");

    private readonly ICatalogFileStore _store;
    private readonly CatalogSpreadsheetReader _reader;
    private readonly CatalogPhotoLibrary _photos;
    private readonly ILogger<CatalogPublisher> _logger;
    private readonly string _publishedCopyPath;
    private readonly string _pendingDirectory;
    private readonly string _fallbackFilePath;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public CatalogPublisher(
        ICatalogFileStore store,
        CatalogSpreadsheetReader reader,
        CatalogPhotoLibrary photos,
        IOptions<CatalogOptions> options,
        IWebHostEnvironment environment,
        ILogger<CatalogPublisher> logger)
    {
        _store = store;
        _reader = reader;
        _photos = photos;
        _logger = logger;
        _publishedCopyPath = options.Value.GetPublishedCopyPath(environment.ContentRootPath);
        _pendingDirectory = options.Value.GetPendingDirectory(environment.ContentRootPath);
        _fallbackFilePath = Path.Combine(environment.ContentRootPath, "Data", "perfumes.json");
        LoadStateFromLocalCopy();
    }

    public string StoreName => _store.DisplayName;

    public DateTimeOffset? PublishedAt { get; private set; }

    public string? PublishedFileName { get; private set; }

    public DateTimeOffset? PreviousPublishedAt { get; private set; }

    public bool HasPrevious { get; private set; }

    /// <summary>Last problem talking to the store (shown in /admin); null when the last operation worked.</summary>
    public string? LastError { get; private set; }

    /// <summary>Downloads the published catalog and the photo list (app start). On failure the local copy keeps the site running.</summary>
    public async Task SyncFromStoreAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var current = await _store.ReadAsync(CurrentPath, cancellationToken);
            if (current is null)
            {
                DeleteLocalCopy();
                PublishedAt = null;
                PublishedFileName = null;
            }
            else
            {
                var catalog = Deserialize(current) ?? throw new CatalogStoreException("O catálogo publicado está corrompido.");
                await WriteLocalCopyAsync(current, cancellationToken);
                PublishedAt = catalog.PublishedAt;
                PublishedFileName = catalog.SourceFileName;
            }

            await LoadPreviousStateAsync(cancellationToken);
            LastError = null;
            _logger.LogInformation("Catalog synchronized from {Store}.", _store.DisplayName);
        }
        catch (Exception exception) when (exception is CatalogStoreException or JsonException or IOException or HttpRequestException)
        {
            LastError = $"Não foi possível baixar o catálogo publicado ({exception.Message}). O site está usando a última cópia salva.";
            _logger.LogError(exception, "Catalog synchronization from {Store} failed.", _store.DisplayName);
        }
        finally
        {
            _gate.Release();
        }

        await _photos.RefreshAsync(cancellationToken);
    }

    /// <summary>Reads the spreadsheet and keeps it as a draft, comparing it with the catalog the site is showing.</summary>
    public async Task<CatalogDraftResult> CreateDraftAsync(Stream stream, string fileName, CancellationToken cancellationToken)
    {
        var safeFileName = Path.GetFileName(fileName);
        var reading = _reader.Read(stream, safeFileName);
        if (!reading.Succeeded)
        {
            return new CatalogDraftResult(null, null, [], 0, false, reading.Warnings, reading.Error);
        }

        DeleteExpiredDrafts();
        var draft = new CatalogDraft(safeFileName, DateTimeOffset.UtcNow, [.. reading.Warnings], [.. reading.Perfumes]);
        var draftId = Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(_pendingDirectory);
        await File.WriteAllBytesAsync(GetDraftPath(draftId), JsonSerializer.SerializeToUtf8Bytes(draft, CatalogJson.Options), cancellationToken);

        var current = ReadShownRecords();
        var changes = Compare(current, draft.Perfumes);
        var unchanged = draft.Perfumes.Count - changes.Count(change => change.Kind != CatalogChangeKind.Removed);
        return new CatalogDraftResult(draftId, draft, changes, unchanged, PublishedAt is null, draft.Warnings, null);
    }

    public async Task<CatalogOperationResult> PublishAsync(string draftId, CancellationToken cancellationToken)
    {
        var draftPath = Guid.TryParseExact(draftId, "N", out _) ? GetDraftPath(draftId) : null;
        if (draftPath is null || !File.Exists(draftPath))
        {
            return new CatalogOperationResult(false, "A prévia expirou ou já foi publicada. Envie a planilha novamente.");
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var draft = JsonSerializer.Deserialize<CatalogDraft>(await File.ReadAllBytesAsync(draftPath, cancellationToken), CatalogJson.Options);
            if (draft is null || draft.Perfumes.Count == 0)
            {
                return new CatalogOperationResult(false, "A prévia está vazia. Envie a planilha novamente.");
            }

            var catalog = new PublishedCatalog(DateTimeOffset.UtcNow, draft.FileName, draft.Perfumes);
            var content = JsonSerializer.SerializeToUtf8Bytes(catalog, CatalogJson.Options);
            var replaced = await _store.ReadAsync(CurrentPath, cancellationToken);
            if (replaced is not null)
            {
                await _store.WriteAsync(PreviousPath, replaced, JsonContentType, cancellationToken);
            }

            await _store.WriteAsync(CurrentPath, content, JsonContentType, cancellationToken);
            await WriteLocalCopyAsync(content, cancellationToken);
            File.Delete(draftPath);

            PreviousPublishedAt = replaced is null ? null : Deserialize(replaced)?.PublishedAt;
            HasPrevious = replaced is not null;
            PublishedAt = catalog.PublishedAt;
            PublishedFileName = catalog.SourceFileName;
            LastError = null;
            _logger.LogInformation("Catalog published from {FileName} with {Count} perfumes.", draft.FileName, draft.Perfumes.Count);
            return new CatalogOperationResult(true, $"Catálogo publicado com {draft.Perfumes.Count} perfumes.");
        }
        catch (Exception exception) when (exception is CatalogStoreException or JsonException or IOException)
        {
            _logger.LogError(exception, "Catalog publication failed.");
            return new CatalogOperationResult(false, $"Não foi possível publicar: {exception.Message}");
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Swaps the current and the previous version, so undoing twice brings the newer one back.</summary>
    public async Task<CatalogOperationResult> UndoAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var previous = await _store.ReadAsync(PreviousPath, cancellationToken);
            var restored = previous is null ? null : Deserialize(previous);
            if (previous is null || restored is null)
            {
                HasPrevious = false;
                return new CatalogOperationResult(false, "Não há versão anterior para restaurar.");
            }

            var current = await _store.ReadAsync(CurrentPath, cancellationToken);
            await _store.WriteAsync(CurrentPath, previous, JsonContentType, cancellationToken);
            if (current is not null)
            {
                await _store.WriteAsync(PreviousPath, current, JsonContentType, cancellationToken);
            }

            await WriteLocalCopyAsync(previous, cancellationToken);
            PreviousPublishedAt = current is null ? null : Deserialize(current)?.PublishedAt;
            HasPrevious = current is not null;
            PublishedAt = restored.PublishedAt;
            PublishedFileName = restored.SourceFileName;
            LastError = null;
            _logger.LogInformation("Catalog restored to the version published at {PublishedAt}.", restored.PublishedAt);
            return new CatalogOperationResult(true, $"Versão anterior restaurada ({restored.Perfumes.Count} perfumes).");
        }
        catch (Exception exception) when (exception is CatalogStoreException or JsonException or IOException)
        {
            _logger.LogError(exception, "Catalog undo failed.");
            return new CatalogOperationResult(false, $"Não foi possível desfazer: {exception.Message}");
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Records the site is showing now: the published catalog or, before the first publication, Data/perfumes.json.</summary>
    public IReadOnlyList<PerfumeRecord> ReadShownRecords()
    {
        try
        {
            if (File.Exists(_publishedCopyPath))
            {
                return Deserialize(File.ReadAllBytes(_publishedCopyPath))?.Perfumes ?? [];
            }

            return File.Exists(_fallbackFilePath)
                ? JsonSerializer.Deserialize<List<PerfumeRecord>>(File.ReadAllBytes(_fallbackFilePath), CatalogJson.Options) ?? []
                : [];
        }
        catch (Exception exception) when (exception is JsonException or IOException)
        {
            _logger.LogWarning(exception, "Could not read the catalog shown on the site.");
            return [];
        }
    }

    public static List<CatalogChange> Compare(IReadOnlyList<PerfumeRecord> current, IReadOnlyList<PerfumeRecord> next)
    {
        var currentById = current.GroupBy(record => record.Id).ToDictionary(group => group.Key, group => group.First());
        var nextIds = next.Select(record => record.Id).ToHashSet();
        var changes = new List<CatalogChange>();

        foreach (var record in next)
        {
            if (!currentById.TryGetValue(record.Id, out var old))
            {
                var sizes = string.Join(", ", (record.Sizes ?? []).Select(size => $"{size.Label} {Money(size.Price)} (estoque {size.Stock})"));
                changes.Add(new CatalogChange(CatalogChangeKind.Added, record.Id, record.Name, [sizes]));
                continue;
            }

            var details = Describe(old, record);
            if (details.Count > 0)
            {
                changes.Add(new CatalogChange(CatalogChangeKind.Changed, record.Id, record.Name, details));
            }
        }

        changes.AddRange(current
            .Where(record => !nextIds.Contains(record.Id))
            .Select(record => new CatalogChange(CatalogChangeKind.Removed, record.Id, record.Name, ["Sai do site (removido da planilha ou marcado como inativo)."])));

        return changes;
    }

    private static List<string> Describe(PerfumeRecord old, PerfumeRecord next)
    {
        var details = new List<string>();
        AddIfChanged(details, "Nome", old.Name, next.Name);
        AddIfChanged(details, "Marca", old.Brand, next.Brand);
        if (old.Gender != next.Gender)
        {
            details.Add($"Gênero: {GenderLabel(old.Gender)} → {GenderLabel(next.Gender)}");
        }

        if (old.IsFeatured != next.IsFeatured)
        {
            details.Add(next.IsFeatured ? "Passa a ser destaque" : "Deixa de ser destaque");
        }

        var oldSizes = (old.Sizes ?? []).GroupBy(size => SizeKey(size.Label)).ToDictionary(group => group.Key, group => group.First());
        var nextSizes = (next.Sizes ?? []).GroupBy(size => SizeKey(size.Label)).ToDictionary(group => group.Key, group => group.First());
        foreach (var (key, size) in nextSizes)
        {
            if (!oldSizes.TryGetValue(key, out var oldSize))
            {
                details.Add($"Novo tamanho {size.Label}: {Money(size.Price)}, estoque {size.Stock}");
                continue;
            }

            if (oldSize.Price != size.Price)
            {
                details.Add($"{size.Label}: preço {Money(oldSize.Price)} → {Money(size.Price)}");
            }

            if (oldSize.Stock != size.Stock)
            {
                details.Add($"{size.Label}: estoque {oldSize.Stock} → {size.Stock}");
            }
        }

        details.AddRange(oldSizes.Where(pair => !nextSizes.ContainsKey(pair.Key)).Select(pair => $"Tamanho {pair.Value.Label} removido"));

        if (!SameText(old.BottleImagePath, next.BottleImagePath))
        {
            details.Add("Imagem do frasco alterada");
        }

        if (!SameText(old.BoxImagePath, next.BoxImagePath))
        {
            details.Add("Imagem da caixa alterada");
        }

        var otherFields = new List<string>();
        AddFieldName(otherFields, "família olfativa", SameText(old.OlfactoryFamily, next.OlfactoryFamily));
        AddFieldName(otherFields, "descrição", SameText(old.Description, next.Description));
        AddFieldName(otherFields, "concentração", SameText(old.Concentration, next.Concentration));
        AddFieldName(otherFields, "fixação", SameText(old.Longevity, next.Longevity));
        AddFieldName(otherFields, "projeção", SameText(old.Projection, next.Projection));
        AddFieldName(otherFields, "estações", SameList(old.Seasons, next.Seasons));
        AddFieldName(otherFields, "períodos", SameList(old.TimesOfDay, next.TimesOfDay));
        AddFieldName(otherFields, "notas", SameList(old.TopNotes, next.TopNotes) && SameList(old.HeartNotes, next.HeartNotes) && SameList(old.BaseNotes, next.BaseNotes));
        AddFieldName(otherFields, "ocasiões", SameList(old.Occasions, next.Occasions));
        if (otherFields.Count > 0)
        {
            details.Add($"Também mudou: {string.Join(", ", otherFields)}");
        }

        return details;
    }

    private static void AddIfChanged(List<string> details, string label, string? oldValue, string? newValue)
    {
        if (!SameText(oldValue, newValue))
        {
            details.Add($"{label}: {Display(oldValue)} → {Display(newValue)}");
        }
    }

    private static void AddFieldName(List<string> fields, string name, bool unchanged)
    {
        if (!unchanged)
        {
            fields.Add(name);
        }
    }

    private static bool SameText(string? first, string? second) =>
        string.Equals(first?.Trim() ?? string.Empty, second?.Trim() ?? string.Empty, StringComparison.Ordinal);

    private static bool SameList(List<string>? first, List<string>? second) =>
        (first ?? []).Select(value => value.Trim()).SequenceEqual((second ?? []).Select(value => value.Trim()), StringComparer.Ordinal);

    private static string SizeKey(string label) => label.Trim().ToLowerInvariant().Replace(" ", string.Empty);

    private static string Display(string? value) => string.IsNullOrWhiteSpace(value) ? "(vazio)" : value.Trim();

    private static string Money(decimal value) => value.ToString("C", Brazil);

    private static string GenderLabel(PerfumeGender gender) => gender == PerfumeGender.Female ? "Feminino" : "Masculino";

    private static PublishedCatalog? Deserialize(byte[] content) => JsonSerializer.Deserialize<PublishedCatalog>(content, CatalogJson.Options);

    private async Task LoadPreviousStateAsync(CancellationToken cancellationToken)
    {
        var previous = await _store.ReadAsync(PreviousPath, cancellationToken);
        HasPrevious = previous is not null;
        PreviousPublishedAt = previous is null ? null : Deserialize(previous)?.PublishedAt;
    }

    private void LoadStateFromLocalCopy()
    {
        try
        {
            if (File.Exists(_publishedCopyPath) && Deserialize(File.ReadAllBytes(_publishedCopyPath)) is { } catalog)
            {
                PublishedAt = catalog.PublishedAt;
                PublishedFileName = catalog.SourceFileName;
            }
        }
        catch (Exception exception) when (exception is JsonException or IOException)
        {
            _logger.LogWarning(exception, "Could not read the local copy of the published catalog.");
        }
    }

    private async Task WriteLocalCopyAsync(byte[] content, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_publishedCopyPath)!);
        var temporary = _publishedCopyPath + ".tmp";
        await File.WriteAllBytesAsync(temporary, content, cancellationToken);
        File.Move(temporary, _publishedCopyPath, overwrite: true);
    }

    private void DeleteLocalCopy()
    {
        if (File.Exists(_publishedCopyPath))
        {
            File.Delete(_publishedCopyPath);
        }
    }

    private string GetDraftPath(string draftId) => Path.Combine(_pendingDirectory, draftId + ".json");

    private void DeleteExpiredDrafts()
    {
        if (!Directory.Exists(_pendingDirectory))
        {
            return;
        }

        foreach (var file in new DirectoryInfo(_pendingDirectory).EnumerateFiles("*.json"))
        {
            if (DateTime.UtcNow - file.LastWriteTimeUtc > DraftLifetime)
            {
                try
                {
                    file.Delete();
                }
                catch (IOException exception)
                {
                    _logger.LogDebug(exception, "Could not delete expired draft {File}.", file.Name);
                }
            }
        }
    }
}
