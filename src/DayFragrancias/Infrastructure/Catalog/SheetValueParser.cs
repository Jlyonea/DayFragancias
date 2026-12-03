using System.Globalization;
using System.Text;
using DayFragrancias.Domain.Entities;
using DayFragrancias.Models;

namespace DayFragrancias.Infrastructure.Catalog;

/// <summary>Converts the free-text cells typed in the spreadsheet into catalog values.</summary>
public static class SheetValueParser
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
}
