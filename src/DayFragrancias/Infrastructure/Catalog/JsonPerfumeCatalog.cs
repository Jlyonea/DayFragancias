using System.Text.Json;
using System.Text.Json.Serialization;
using DayFragrancias.Application.Interfaces;
using DayFragrancias.Domain.Entities;
using DayFragrancias.Models;

namespace DayFragrancias.Infrastructure.Catalog;

/// <summary>Loads products from Data/perfumes.json and reloads them whenever the file changes.</summary>
public sealed class JsonPerfumeCatalog : IPerfumeCatalog
{
    private const int FamilyMatchWeight = 3;
    private const int NoteMatchWeight = 1;
    private const int BrandMatchWeight = 1;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly char[] FamilySeparators = ['/', ',', '-'];

    private readonly string _filePath;
    private readonly ILogger<JsonPerfumeCatalog> _logger;
    private readonly Lock _sync = new();
    private IReadOnlyList<PerfumeViewModel> _perfumes = [];
    private DateTime _loadedWriteTimeUtc = DateTime.MinValue;

    public JsonPerfumeCatalog(IWebHostEnvironment environment, ILogger<JsonPerfumeCatalog> logger)
    {
        _filePath = Path.Combine(environment.ContentRootPath, "Data", "perfumes.json");
        _logger = logger;
    }

    public IReadOnlyList<PerfumeViewModel> GetAll()
    {
        if (!File.Exists(_filePath))
        {
            _logger.LogWarning("Catalog file not found at {FilePath}.", _filePath);
            return [];
        }

        var writeTimeUtc = File.GetLastWriteTimeUtc(_filePath);
        lock (_sync)
        {
            if (writeTimeUtc != _loadedWriteTimeUtc)
            {
                _perfumes = Load();
                _loadedWriteTimeUtc = writeTimeUtc;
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

    private List<PerfumeViewModel> Load()
    {
        try
        {
            using var stream = File.OpenRead(_filePath);
            var records = JsonSerializer.Deserialize<List<PerfumeRecord>>(stream, SerializerOptions) ?? [];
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
            _logger.LogError(exception, "Failed to load catalog file {FilePath}. Keeping previous data.", _filePath);
            return [.. _perfumes];
        }
    }

    private static PerfumeViewModel ToViewModel(PerfumeRecord record) => new()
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
        BottleImagePath = record.BottleImagePath ?? string.Empty,
        BoxImagePath = string.IsNullOrWhiteSpace(record.BoxImagePath) ? null : record.BoxImagePath,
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

    private sealed record PerfumeRecord(
        int Id,
        string Name,
        string? Brand,
        PerfumeGender Gender,
        bool IsFeatured,
        string? OlfactoryFamily,
        string? Description,
        string? Concentration,
        string? Longevity,
        string? Projection,
        List<string>? Seasons,
        List<string>? TimesOfDay,
        string? BottleImagePath,
        string? BoxImagePath,
        List<string>? TopNotes,
        List<string>? HeartNotes,
        List<string>? BaseNotes,
        List<string>? Occasions,
        List<SizeRecord>? Sizes);

    private sealed record SizeRecord(string Label, decimal Price, int Stock);
}
