using System.Globalization;
using System.Text;

namespace DayFragrancias.Models;

/// <summary>Canonical values and helpers used to render the perfume fact sheet (season, time of day, intensity meters).</summary>
public static class PerfumeProfile
{
    public const int MeterLevels = 4;

    public static IReadOnlyList<ProfileOption> Seasons { get; } =
    [
        new("Primavera", "note-flower"),
        new("Verão", "ui-sun"),
        new("Outono", "note-leaf"),
        new("Inverno", "ui-snow")
    ];

    public static IReadOnlyList<ProfileOption> TimesOfDay { get; } =
    [
        new("Dia", "ui-sun"),
        new("Noite", "ui-moon")
    ];

    private static readonly (string Keyword, string Icon)[] OccasionIcons =
    [
        ("trabalho", "ui-occ-work"),
        ("reuni", "ui-occ-work"),
        ("faculdade", "ui-occ-work"),
        ("encontro", "ui-occ-date"),
        ("jantar", "ui-occ-dinner"),
        ("festas ao ar livre", "ui-occ-outdoor"),
        ("festa", "ui-occ-party"),
        ("balada", "ui-occ-party"),
        ("casamento", "ui-occ-formal"),
        ("formais", "ui-occ-formal"),
        ("especiais", "ui-occ-formal"),
        ("praia", "ui-occ-outdoor"),
        ("passeio", "ui-occ-outdoor"),
        ("esporte", "ui-occ-sport"),
        ("academia", "ui-occ-sport"),
        ("dia a dia", "ui-occ-daily")
    ];

    public static bool Contains(IEnumerable<string> values, string option) =>
        values.Any(value => Normalize(value) == Normalize(option));

    /// <summary>Seasons and times of day have dedicated fields, so they must not be listed as occasions.</summary>
    public static bool IsSeasonOrTimeOfDay(string value) =>
        Contains(Seasons.Select(option => option.Label), value) || Contains(TimesOfDay.Select(option => option.Label), value);

    public static string GetOccasionIcon(string occasion)
    {
        var text = Normalize(occasion);
        foreach (var (keyword, icon) in OccasionIcons)
        {
            if (text.Contains(keyword, StringComparison.Ordinal))
            {
                return icon;
            }
        }

        return "ui-occ-default";
    }

    /// <summary>Maps the projection text to a 1-4 level (0 when unknown).</summary>
    public static int GetProjectionLevel(string projection) =>
        Normalize(projection) switch
        {
            "" => 0,
            var text when text.StartsWith("muito forte") || text.StartsWith("enorme") => 4,
            var text when text.StartsWith("forte") || text.StartsWith("alta") => 3,
            var text when text.StartsWith("moderada") || text.StartsWith("media") => 2,
            _ => 1
        };

    /// <summary>Maps the longevity text (e.g. "Alta (8h+)") to a 1-4 level (0 when unknown).</summary>
    public static int GetLongevityLevel(string longevity) =>
        Normalize(longevity) switch
        {
            "" => 0,
            var text when text.StartsWith("muito alta") || text.StartsWith("extrema") => 4,
            var text when text.StartsWith("alta") => 3,
            var text when text.StartsWith("moderada") || text.StartsWith("media") => 2,
            _ => 1
        };

    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);
        foreach (var character in value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(character);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}

public sealed record ProfileOption(string Label, string Icon);
