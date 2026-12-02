using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using DayFragrancias.Domain.Entities;

namespace DayFragrancias.Infrastructure.Catalog;

/// <summary>One perfume as stored in the catalog JSON files (Data/perfumes.json and the spreadsheet cache).</summary>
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
