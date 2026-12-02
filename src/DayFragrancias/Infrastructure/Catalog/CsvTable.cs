using System.Text;
using DayFragrancias.Models;

namespace DayFragrancias.Infrastructure.Catalog;

/// <summary>CSV export of one spreadsheet tab: the first row holds the headers, matched ignoring case and accents.</summary>
public sealed class CsvTable
{
    private readonly Dictionary<string, int> _columns;

    private CsvTable(Dictionary<string, int> columns, IReadOnlyList<CsvRow> rows)
    {
        _columns = columns;
        Rows = rows;
    }

    /// <summary>Data rows that have at least one filled cell.</summary>
    public IReadOnlyList<CsvRow> Rows { get; }

    public static CsvTable Parse(string text) => FromRecords(ReadRecords(text.TrimStart('\uFEFF')));

    /// <summary>Builds the table from rows already split into cells (index 0 = sheet row 1).</summary>
    public static CsvTable FromRecords(IReadOnlyList<IReadOnlyList<string>> records)
    {
        var columns = new Dictionary<string, int>(StringComparer.Ordinal);
        if (records.Count > 0)
        {
            for (var index = 0; index < records[0].Count; index++)
            {
                var key = NormalizeHeader(records[0][index]);
                if (key.Length > 0)
                {
                    columns.TryAdd(key, index);
                }
            }
        }

        var rows = new List<CsvRow>();
        for (var index = 1; index < records.Count; index++)
        {
            if (records[index].Any(cell => !string.IsNullOrWhiteSpace(cell)))
            {
                rows.Add(new CsvRow(columns, records[index], index + 1));
            }
        }

        return new CsvTable(columns, rows);
    }

    public bool HasColumn(params string[] names) => names.Any(name => _columns.ContainsKey(NormalizeHeader(name)));

    internal static string NormalizeHeader(string? header)
    {
        var builder = new StringBuilder();
        foreach (var character in PerfumeProfile.Normalize(header))
        {
            if (char.IsLetterOrDigit(character))
            {
                builder.Append(character);
            }
            else if (builder.Length > 0 && builder[^1] != ' ')
            {
                builder.Append(' ');
            }
        }

        return builder.ToString().TrimEnd();
    }

    private static List<List<string>> ReadRecords(string text)
    {
        var records = new List<List<string>>();
        var record = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;

        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (inQuotes)
            {
                if (character != '"')
                {
                    field.Append(character);
                }
                else if (index + 1 < text.Length && text[index + 1] == '"')
                {
                    field.Append('"');
                    index++;
                }
                else
                {
                    inQuotes = false;
                }

                continue;
            }

            switch (character)
            {
                case '"':
                    inQuotes = true;
                    break;
                case ',':
                    record.Add(field.ToString());
                    field.Clear();
                    break;
                case '\r':
                    break;
                case '\n':
                    record.Add(field.ToString());
                    field.Clear();
                    records.Add(record);
                    record = [];
                    break;
                default:
                    field.Append(character);
                    break;
            }
        }

        if (field.Length > 0 || record.Count > 0)
        {
            record.Add(field.ToString());
            records.Add(record);
        }

        return records;
    }
}

public sealed class CsvRow(IReadOnlyDictionary<string, int> columns, IReadOnlyList<string> cells, int sheetRow)
{
    /// <summary>Row number as shown in the spreadsheet (the header is row 1).</summary>
    public int SheetRow { get; } = sheetRow;

    /// <summary>Trimmed value of the first matching column; empty when the column or the cell is missing.</summary>
    public string Get(params string[] names)
    {
        foreach (var name in names)
        {
            if (columns.TryGetValue(CsvTable.NormalizeHeader(name), out var index))
            {
                return index < cells.Count ? cells[index].Trim() : string.Empty;
            }
        }

        return string.Empty;
    }
}
