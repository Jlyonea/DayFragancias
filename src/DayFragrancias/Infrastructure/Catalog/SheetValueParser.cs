using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DayFragrancias.Domain.Entities;
using DayFragrancias.Models;

namespace DayFragrancias.Infrastructure.Catalog;

/// <summary>Converts the free-text cells typed in the spreadsheet into catalog values.</summary>
public static partial class SheetValueParser
{
    private static readonly char[] ListSeparators = [',', ';', '\n'];

    public static List<string> ParseList(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? []
            : value.Split(ListSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

    /// <summary>Blank cells use the default; "sim", "s", "x", "1", "true" and "yes" mean yes.</summary>
    public static bool ParseYesNo(string? value, bool defaultValue) =>
        PerfumeProfile.Normalize(value) switch
        {
            "" => defaultValue,
            "sim" or "s" or "x" or "1" or "true" or "yes" or "verdadeiro" => true,
            _ => false
        };

    public static PerfumeGender? ParseGender(string? value) =>
        PerfumeProfile.Normalize(value) switch
        {
            "masculino" or "m" or "male" or "homem" => PerfumeGender.Male,
            "feminino" or "f" or "female" or "mulher" => PerfumeGender.Female,
            _ => null
        };

    /// <summary>Accepts "R$ 1.299,90", "289,90", "289.90" and plain numbers.</summary>
    public static bool TryParseDecimal(string? value, out decimal result)
    {
        result = 0m;
        var builder = new StringBuilder();
        foreach (var character in value ?? string.Empty)
        {
            if (char.IsDigit(character) || character is ',' or '.' or '-')
            {
                builder.Append(character);
            }
        }

        var text = builder.ToString();
        if (text.Length == 0)
        {
            return false;
        }

        var lastComma = text.LastIndexOf(',');
        var lastDot = text.LastIndexOf('.');
        if (lastComma >= 0 && lastDot >= 0)
        {
            var decimalSeparator = lastComma > lastDot ? ',' : '.';
            var groupSeparator = decimalSeparator == ',' ? "." : ",";
            text = text.Replace(groupSeparator, string.Empty).Replace(decimalSeparator, '.');
        }
        else if (lastComma >= 0)
        {
            text = text.Count(character => character == ',') > 1 ? text.Replace(",", string.Empty) : text.Replace(',', '.');
        }
        else if (lastDot >= 0 && (text.Count(character => character == '.') > 1 || text.Length - lastDot - 1 == 3))
        {
            text = text.Replace(".", string.Empty);
        }

        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out result);
    }

    public static bool TryParseInt(string? value, out int result)
    {
        result = 0;
        if (!TryParseDecimal(value, out var number) || number != decimal.Truncate(number) || number is > int.MaxValue or < int.MinValue)
        {
            return false;
        }

        result = (int)number;
        return true;
    }

    /// <summary>
    /// Turns a Google Sheets link into its CSV download address. Browser links (…/d/{id}/edit#gid=N) become …/export?format=csv&amp;gid=N;
    /// "publish to web" links (…/d/e/{id}/pubhtml) become …/pub?output=csv. Other links are returned unchanged.
    /// </summary>
    public static string ToCsvUrl(string url)
    {
        url = url.Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || !uri.Host.Equals("docs.google.com", StringComparison.OrdinalIgnoreCase))
        {
            return url;
        }

        var gid = GidRegex().Match(uri.Fragment + "&" + uri.Query) is { Success: true } match ? match.Groups[1].Value : null;
        var gidQuery = gid is null ? string.Empty : $"&gid={gid}";

        var published = PublishedSheetRegex().Match(uri.AbsolutePath);
        if (published.Success)
        {
            return url.Contains("output=csv", StringComparison.OrdinalIgnoreCase)
                ? url
                : $"https://docs.google.com/spreadsheets/d/e/{published.Groups[1].Value}/pub?output=csv{gidQuery}{(gid is null ? string.Empty : "&single=true")}";
        }

        var sheet = SheetRegex().Match(uri.AbsolutePath);
        if (sheet.Success)
        {
            return $"https://docs.google.com/spreadsheets/d/{sheet.Groups[1].Value}/export?format=csv{gidQuery}";
        }

        return url;
    }

    /// <summary>File id of a Google Drive link (…/file/d/{id}/view, open?id=, uc?id=, thumbnail?id=); null otherwise.</summary>
    public static string? GetDriveFileId(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            || !(uri.Host.Equals("drive.google.com", StringComparison.OrdinalIgnoreCase)
                || uri.Host.Equals("drive.usercontent.google.com", StringComparison.OrdinalIgnoreCase)
                || uri.Host.Equals("docs.google.com", StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        var path = DriveFilePathRegex().Match(uri.AbsolutePath);
        if (path.Success)
        {
            return path.Groups[1].Value;
        }

        var query = DriveIdQueryRegex().Match(uri.Query);
        return query.Success ? query.Groups[1].Value : null;
    }

    [GeneratedRegex(@"[#&?]gid=(\d+)")]
    private static partial Regex GidRegex();

    [GeneratedRegex(@"/spreadsheets/d/e/([\w-]+)")]
    private static partial Regex PublishedSheetRegex();

    [GeneratedRegex(@"/spreadsheets/d/([\w-]+)")]
    private static partial Regex SheetRegex();

    [GeneratedRegex(@"/file/d/([\w-]+)")]
    private static partial Regex DriveFilePathRegex();

    [GeneratedRegex(@"[?&]id=([\w-]+)")]
    private static partial Regex DriveIdQueryRegex();
}
