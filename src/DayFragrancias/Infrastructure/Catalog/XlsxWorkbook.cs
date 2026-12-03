using System.Globalization;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace DayFragrancias.Infrastructure.Catalog;

/// <summary>
/// Minimal reader for the tabs of an uploaded .xlsx file (cell values as last saved, formulas included), exposed as <see cref="CsvTable"/>.
/// </summary>
public static class XlsxWorkbook
{
    private const int MaxColumns = 16384;

    // A real catalog sheet is a few hundred KB uncompressed; the limit stops files crafted to expand into gigabytes.
    private const long MaxEntryBytes = 50L * 1024 * 1024;

    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace DocumentRelationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRelationships = "http://schemas.openxmlformats.org/package/2006/relationships";

    /// <summary>Reads the requested tabs, matched ignoring case and accents. Throws <see cref="InvalidDataException"/> when the file or a tab cannot be read.</summary>
    public static IReadOnlyDictionary<string, CsvTable> ReadTables(Stream stream, string fileName, params string[] tabNames)
    {
        ZipArchive archive;
        try
        {
            archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        }
        catch (Exception exception) when (exception is InvalidDataException or ArgumentException or IOException)
        {
            throw InvalidFile(fileName, exception);
        }

        using (archive)
        {
            var sharedStrings = ReadSharedStrings(archive, fileName);
            var sheetPaths = ReadSheetPaths(archive, fileName);

            var tables = new Dictionary<string, CsvTable>(StringComparer.Ordinal);
            foreach (var tabName in tabNames)
            {
                if (!sheetPaths.TryGetValue(CsvTable.NormalizeHeader(tabName), out var sheetPath) || archive.GetEntry(sheetPath) is not { } entry)
                {
                    throw new InvalidDataException($"A aba {tabName} não foi encontrada no arquivo {fileName}.");
                }

                tables[tabName] = CsvTable.FromRecords(ReadRows(entry, sharedStrings, fileName));
            }

            return tables;
        }
    }

    private static List<string> ReadSharedStrings(ZipArchive archive, string fileName)
    {
        var entry = archive.GetEntry("xl/sharedStrings.xml");
        if (entry is null)
        {
            return [];
        }

        return Load(entry, fileName).Root?.Elements(Main + "si").Select(ReadText).ToList() ?? [];
    }

    private static Dictionary<string, string> ReadSheetPaths(ZipArchive archive, string fileName)
    {
        var workbookEntry = archive.GetEntry("xl/workbook.xml");
        var relationshipsEntry = archive.GetEntry("xl/_rels/workbook.xml.rels");
        if (workbookEntry is null || relationshipsEntry is null)
        {
            throw InvalidFile(fileName, null);
        }

        var targets = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var relationship in Load(relationshipsEntry, fileName).Root?.Elements(PackageRelationships + "Relationship") ?? [])
        {
            if ((string?)relationship.Attribute("Id") is { } id && (string?)relationship.Attribute("Target") is { } target)
            {
                targets.TryAdd(id, target);
            }
        }

        var paths = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var sheet in Load(workbookEntry, fileName).Root?.Element(Main + "sheets")?.Elements(Main + "sheet") ?? [])
        {
            if ((string?)sheet.Attribute("name") is { } name
                && (string?)sheet.Attribute(DocumentRelationships + "id") is { } id
                && targets.TryGetValue(id, out var target))
            {
                paths.TryAdd(CsvTable.NormalizeHeader(name), target.StartsWith('/') ? target.TrimStart('/') : "xl/" + target);
            }
        }

        return paths;
    }

    /// <summary>One list per sheet row (index 0 = row 1), so row numbers in warnings match the spreadsheet.</summary>
    private static List<List<string>> ReadRows(ZipArchiveEntry entry, List<string> sharedStrings, string fileName)
    {
        var records = new List<List<string>>();
        var sheetData = Load(entry, fileName).Root?.Element(Main + "sheetData");
        if (sheetData is null)
        {
            return records;
        }

        foreach (var row in sheetData.Elements(Main + "row"))
        {
            var values = new List<(int Column, string Value)>();
            var nextColumn = 0;
            foreach (var cell in row.Elements(Main + "c"))
            {
                var column = GetColumnIndex((string?)cell.Attribute("r")) ?? nextColumn;
                nextColumn = column + 1;
                var value = ReadCellValue(cell, sharedStrings);
                if (value.Length > 0 && column < MaxColumns)
                {
                    values.Add((column, value));
                }
            }

            // Rows that only carry formatting are skipped without allocating anything.
            if (values.Count == 0)
            {
                continue;
            }

            var rowIndex = (int?)row.Attribute("r") is int number && number > 0 ? number - 1 : records.Count;
            while (records.Count <= rowIndex)
            {
                records.Add([]);
            }

            var cells = records[rowIndex];
            foreach (var (column, value) in values)
            {
                while (cells.Count <= column)
                {
                    cells.Add(string.Empty);
                }

                cells[column] = value;
            }
        }

        return records;
    }

    private static string ReadCellValue(XElement cell, List<string> sharedStrings)
    {
        var raw = cell.Element(Main + "v")?.Value;
        return (string?)cell.Attribute("t") switch
        {
            "s" => int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) && index >= 0 && index < sharedStrings.Count
                ? sharedStrings[index]
                : string.Empty,
            "inlineStr" => cell.Element(Main + "is") is { } inline ? ReadText(inline) : string.Empty,
            "b" => raw switch { "1" => "TRUE", "0" => "FALSE", _ => string.Empty },
            "e" => string.Empty,
            "str" or "d" => raw ?? string.Empty,
            _ => FormatNumber(raw)
        };
    }

    /// <summary>Numbers use a decimal comma ("289,9") so <see cref="SheetValueParser"/> never mistakes a decimal point for a thousands separator.</summary>
    private static string FormatNumber(string? raw) =>
        double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            ? number.ToString("0.##########", CultureInfo.InvariantCulture).Replace('.', ',')
            : raw ?? string.Empty;

    /// <summary>Text of a shared or inline string, joining rich-text runs and ignoring phonetic hints.</summary>
    private static string ReadText(XElement element) =>
        string.Concat(element.Descendants(Main + "t")
            .Where(text => !text.Ancestors(Main + "rPh").Any())
            .Select(text => text.Value));

    private static int? GetColumnIndex(string? reference)
    {
        if (string.IsNullOrEmpty(reference))
        {
            return null;
        }

        var index = 0;
        var letters = 0;
        foreach (var character in reference)
        {
            var upper = char.ToUpperInvariant(character);
            if (upper is < 'A' or > 'Z')
            {
                break;
            }

            index = (index * 26) + (upper - 'A' + 1);
            letters++;
        }

        return letters == 0 ? null : index - 1;
    }

    private static XDocument Load(ZipArchiveEntry entry, string fileName)
    {
        if (entry.Length > MaxEntryBytes)
        {
            throw new InvalidDataException($"O arquivo {fileName} é grande demais para uma planilha de catálogo.");
        }

        try
        {
            using var stream = entry.Open();
            return XDocument.Load(stream);
        }
        catch (Exception exception) when (exception is XmlException or InvalidDataException)
        {
            throw InvalidFile(fileName, exception);
        }
    }

    private static InvalidDataException InvalidFile(string fileName, Exception? innerException) =>
        new($"O arquivo {fileName} não é uma planilha .xlsx válida. Salve-o novamente no Excel como \"Pasta de Trabalho do Excel (.xlsx)\".", innerException);
}
