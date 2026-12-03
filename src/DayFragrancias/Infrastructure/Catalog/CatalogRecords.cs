using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using DayFragrancias.Domain.Entities;

namespace DayFragrancias.Infrastructure.Catalog;

/// <summary>One perfume as stored in the catalog JSON files (Data/perfumes.json and the published catalog).</summary>
public sealed record PerfumeRecord(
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

public sealed record SizeRecord(string Label, decimal Price, int Stock);

/// <summary>Catalog published from /admin/catalogo (catalog/current.json in the store and its local copy).</summary>
public sealed record PublishedCatalog(DateTimeOffset PublishedAt, string? SourceFileName, List<PerfumeRecord> Perfumes);

public static class CatalogJson
{
    public static JsonSerializerOptions Options { get; } = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };
}
