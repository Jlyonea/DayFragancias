using System.Text.Json;
using DayFragrancias.Application.Interfaces;
using DayFragrancias.Domain.Entities;
using DayFragrancias.Models;
using Microsoft.Extensions.Options;

namespace DayFragrancias.Infrastructure.Catalog;

/// <summary>
/// Loads products from the catalog published in /admin/catalogo (local copy) or, before the first publication, from Data/perfumes.json.
/// Reloads whenever the file changes or a photo (or its link to a perfume) changes, so image addresses follow the photos.
/// </summary>
public sealed class JsonPerfumeCatalog : IPerfumeCatalog
{
    private const int FamilyMatchWeight = 3;
    private const int NoteMatchWeight = 1;
    private const int BrandMatchWeight = 1;
    private const string DefaultFemaleImage = "~/images/perfumes/female-1.svg";
    private const string DefaultMaleImage = "~/images/perfumes/male-1.svg";

    private static readonly char[] FamilySeparators = ['/', ',', '-'];

    private readonly string _fallbackFilePath;
    private readonly string _publishedFilePath;
    private readonly CatalogPhotoLibrary _photos;
    private readonly CatalogImageResolver _imageResolver;
    private readonly ILogger<JsonPerfumeCatalog> _logger;
    private readonly Lock _sync = new();
    private IReadOnlyList<PerfumeViewModel> _perfumes = [];
    private string? _loadedFilePath;
    private DateTime _loadedWriteTimeUtc = DateTime.MinValue;
    private int _loadedPhotoVersion = -1;

    public JsonPerfumeCatalog(
        IWebHostEnvironment environment,
        IOptions<CatalogOptions> options,
        CatalogPhotoLibrary photos,
        CatalogImageResolver imageResolver,
        ILogger<JsonPerfumeCatalog> logger)
    {
        _fallbackFilePath = Path.Combine(environment.ContentRootPath, "Data", "perfumes.json");
        _publishedFilePath = options.Value.GetPublishedCopyPath(environment.ContentRootPath);
        _photos = photos;
        _imageResolver = imageResolver;
        _logger = logger;
    }

    public IReadOnlyList<PerfumeViewModel> GetAll()
    {
        var filePath = File.Exists(_publishedFilePath) ? _publishedFilePath : _fallbackFilePath;
        if (!File.Exists(filePath))
        {
            _logger.LogWarning("Catalog file not found at {FilePath}.", filePath);
            return [];
        }

        var writeTimeUtc = File.GetLastWriteTimeUtc(filePath);
        var photoVersion = _photos.Version;
        lock (_sync)
        {
            if (writeTimeUtc != _loadedWriteTimeUtc || filePath != _loadedFilePath || photoVersion != _loadedPhotoVersion)
            {
                _perfumes = Load(filePath, isPublished: filePath == _publishedFilePath);
                _loadedWriteTimeUtc = writeTimeUtc;
                _loadedFilePath = filePath;
                _loadedPhotoVersion = photoVersion;
            }

            return _perfumes;
        }
    }

    public IReadOnlyList<PerfumeViewModel> GetByGender(PerfumeGender gender) =>
        GetAll().Where(perfume => perfume.Gender == gender).ToList();

    public IReadOnlyList<PerfumeViewModel> GetSimilar(PerfumeViewModel perfume, int count)
    {
        var families = GetFamilyTokens(perfume);
        var notes = GetNotes(perfume);

        return GetAll()
            .Where(candidate => candidate.Id != perfume.Id && candidate.Gender == perfume.Gender)
            .Select(candidate => new
            {
                Perfume = candidate,
                Score = (GetFamilyTokens(candidate).Intersect(families).Count() * FamilyMatchWeight)
                    + (GetNotes(candidate).Intersect(notes).Count() * NoteMatchWeight)
                    + (string.Equals(candidate.Brand, perfume.Brand, StringComparison.OrdinalIgnoreCase) ? BrandMatchWeight : 0)
            })
            .Where(match => match.Score > 0)
            .OrderByDescending(match => match.Perfume.IsAvailable)
            .ThenByDescending(match => match.Score)
            .ThenBy(match => match.Perfume.Name, StringComparer.CurrentCulture)
            .Take(count)
            .Select(match => match.Perfume)
            .ToList();
    }

    private List<PerfumeViewModel> Load(string filePath, bool isPublished)
    {
        try
        {
            using var stream = File.OpenRead(filePath);
            var records = (isPublished
                ? JsonSerializer.Deserialize<PublishedCatalog>(stream, CatalogJson.Options)?.Perfumes
                : JsonSerializer.Deserialize<List<PerfumeRecord>>(stream, CatalogJson.Options)) ?? [];
            var perfumes = new List<PerfumeViewModel>(records.Count);
            var seenIds = new HashSet<int>();

            foreach (var record in records)
            {
                if (string.IsNullOrWhiteSpace(record.Name) || record.Sizes is not { Count: > 0 })
                {
                    _logger.LogWarning("Catalog entry {Id} skipped: name and at least one size are required.", record.Id);
                    continue;
                }

                if (!seenIds.Add(record.Id))
                {
                    _logger.LogWarning("Catalog entry {Id} skipped: duplicated id.", record.Id);
                    continue;
                }

                perfumes.Add(ToViewModel(record));
            }

            _logger.LogInformation("Catalog loaded with {Count} perfumes.", perfumes.Count);
            return perfumes;
        }
        catch (Exception exception) when (exception is JsonException or IOException)
        {
            _logger.LogError(exception, "Failed to load catalog file {FilePath}. Keeping previous data.", filePath);
            return [.. _perfumes];
        }
    }

    private PerfumeViewModel ToViewModel(PerfumeRecord record) => new()
    {
        Id = record.Id,
        Name = record.Name.Trim(),
        Brand = record.Brand?.Trim() ?? string.Empty,
        Gender = record.Gender,
        IsFeatured = record.IsFeatured,
        OlfactoryFamily = record.OlfactoryFamily?.Trim() ?? string.Empty,
        Description = record.Description?.Trim() ?? string.Empty,
        Concentration = record.Concentration?.Trim() ?? string.Empty,
        Longevity = record.Longevity?.Trim() ?? string.Empty,
        Projection = record.Projection?.Trim() ?? string.Empty,
        Seasons = CleanList(record.Seasons),
        TimesOfDay = CleanList(record.TimesOfDay),
        BottleImagePath = _photos.FindLinkedUrl(record.Id, PhotoSlot.Bottle)
            ?? _imageResolver.Resolve(record.BottleImagePath)
            ?? (record.Gender == PerfumeGender.Female ? DefaultFemaleImage : DefaultMaleImage),
        BoxImagePath = _photos.FindLinkedUrl(record.Id, PhotoSlot.Box) ?? _imageResolver.Resolve(record.BoxImagePath),
        TopNotes = record.TopNotes ?? [],
        HeartNotes = record.HeartNotes ?? [],
        BaseNotes = record.BaseNotes ?? [],
        Occasions = CleanList(record.Occasions).Where(occasion => !PerfumeProfile.IsSeasonOrTimeOfDay(occasion)).ToList(),
        Sizes = record.Sizes!
            .Where(size => !string.IsNullOrWhiteSpace(size.Label) && size.Price > 0)
            .Select(size => new PerfumeSizeViewModel
            {
                Label = size.Label.Trim(),
                Price = size.Price,
                Stock = Math.Max(0, size.Stock)
            })
            .ToList()
    };

    private static List<string> CleanList(List<string>? values) =>
        values?
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList() ?? [];

    private static HashSet<string> GetFamilyTokens(PerfumeViewModel perfume) =>
        perfume.OlfactoryFamily
            .Split(FamilySeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static HashSet<string> GetNotes(PerfumeViewModel perfume) =>
        perfume.TopNotes
            .Concat(perfume.HeartNotes)
            .Concat(perfume.BaseNotes)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
}
