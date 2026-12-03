using DayFragrancias.Models;

namespace DayFragrancias.Infrastructure.Catalog;

public sealed record CatalogReadResult(IReadOnlyList<PerfumeRecord> Perfumes, IReadOnlyList<string> Warnings, string? Error)
{
    public bool Succeeded => Error is null;
}

/// <summary>
/// Reads the "Perfumes" and "Tamanhos" tabs of an uploaded .xlsx file into catalog records. Rows with problems are skipped and reported
/// as warnings; image cells keep the typed text and are resolved when the catalog is loaded, so photos uploaded later show up.
/// A photo linked to the perfume in Catálogo > Fotos wins over the cell, so the cell is not checked then.
/// </summary>
public sealed class CatalogSpreadsheetReader(CatalogImageResolver imageResolver, CatalogPhotoLibrary photos)
{
    private const int MaxWarnings = 60;
    private const string PerfumesTab = "Perfumes";
    private const string SizesTab = "Tamanhos";

    private static readonly HashSet<string> AllKeywords = new(StringComparer.Ordinal) { "todas", "todos", "ambos", "qualquer" };

    public CatalogReadResult Read(Stream stream, string fileName)
    {
        var warnings = new List<string>();
        CsvTable perfumesTable;
        CsvTable sizesTable;
        try
        {
            var tables = XlsxWorkbook.ReadTables(stream, fileName, PerfumesTab, SizesTab);
            perfumesTable = tables[PerfumesTab];
            sizesTable = tables[SizesTab];
        }
        catch (InvalidDataException exception)
        {
            return Failure(exception.Message, warnings);
        }

        if (!perfumesTable.HasColumn("Nome") || !perfumesTable.HasColumn("ID"))
        {
            return Failure("A aba Perfumes não tem as colunas \"ID\" e \"Nome\". Use a planilha modelo sem renomear os cabeçalhos.", warnings);
        }

        if (!sizesTable.HasColumn("Tamanho") || !sizesTable.HasColumn("Preço"))
        {
            return Failure("A aba Tamanhos não tem as colunas \"Tamanho\" e \"Preço\". Use a planilha modelo sem renomear os cabeçalhos.", warnings);
        }

        var sizesByPerfume = ReadSizes(sizesTable, warnings);
        var records = new List<PerfumeRecord>();
        var seenIds = new HashSet<int>();
        foreach (var row in perfumesTable.Rows)
        {
            var record = ReadPerfume(row, sizesByPerfume, seenIds, warnings);
            if (record is not null)
            {
                records.Add(record);
            }
        }

        foreach (var orphanId in sizesByPerfume.Keys.Where(id => !seenIds.Contains(id)))
        {
            AddWarning(warnings, $"Tamanhos: o ID de perfume {orphanId} não existe na aba Perfumes.");
        }

        return records.Count == 0
            ? Failure("Nenhum perfume válido foi encontrado na planilha.", warnings)
            : new CatalogReadResult(records, warnings, null);
    }

    private static Dictionary<int, List<SizeRecord>> ReadSizes(CsvTable table, List<string> warnings)
    {
        var sizes = new Dictionary<int, List<SizeRecord>>();
        foreach (var row in table.Rows)
        {
            var where = $"Tamanhos, linha {row.SheetRow}";
            if (!SheetValueParser.TryParseInt(row.Get("ID perfume", "ID do perfume", "ID"), out var perfumeId) || perfumeId <= 0)
            {
                AddWarning(warnings, $"{where}: \"ID perfume\" inválido.");
                continue;
            }

            var label = row.Get("Tamanho");
            if (label.Length == 0)
            {
                AddWarning(warnings, $"{where}: \"Tamanho\" vazio.");
                continue;
            }

            if (!SheetValueParser.TryParseDecimal(row.Get("Preço", "Preco", "Valor"), out var price) || price <= 0)
            {
                AddWarning(warnings, $"{where}: \"Preço\" inválido.");
                continue;
            }

            var stockText = row.Get("Estoque", "Quantidade");
            var stock = 0;
            if (stockText.Length > 0 && !SheetValueParser.TryParseInt(stockText, out stock))
            {
                AddWarning(warnings, $"{where}: \"Estoque\" inválido; considerado 0.");
                stock = 0;
            }

            if (!sizes.TryGetValue(perfumeId, out var list))
            {
                sizes[perfumeId] = list = [];
            }

            list.Add(new SizeRecord(label, decimal.Round(price, 2), Math.Max(0, stock)));
        }

        return sizes;
    }

    private PerfumeRecord? ReadPerfume(CsvRow row, Dictionary<int, List<SizeRecord>> sizesByPerfume, HashSet<int> seenIds, List<string> warnings)
    {
        var where = $"Perfumes, linha {row.SheetRow}";
        if (!SheetValueParser.ParseYesNo(row.Get("Ativo", "Ativo no site"), defaultValue: true))
        {
            if (SheetValueParser.TryParseInt(row.Get("ID"), out var hiddenId))
            {
                seenIds.Add(hiddenId);
            }

            return null;
        }

        if (!SheetValueParser.TryParseInt(row.Get("ID"), out var id) || id <= 0)
        {
            AddWarning(warnings, $"{where}: \"ID\" inválido (use um número inteiro maior que zero).");
            return null;
        }

        if (!seenIds.Add(id))
        {
            AddWarning(warnings, $"{where}: ID {id} repetido; linha ignorada.");
            return null;
        }

        var name = row.Get("Nome");
        if (name.Length == 0)
        {
            AddWarning(warnings, $"{where}: \"Nome\" vazio.");
            return null;
        }

        var gender = SheetValueParser.ParseGender(row.Get("Gênero", "Genero"));
        if (gender is null)
        {
            AddWarning(warnings, $"{where} ({name}): \"Gênero\" deve ser Masculino ou Feminino.");
            return null;
        }

        if (!sizesByPerfume.TryGetValue(id, out var sizes) || sizes.Count == 0)
        {
            AddWarning(warnings, $"{where} ({name}): nenhum tamanho válido na aba Tamanhos para o ID {id}.");
            return null;
        }

        var bottleImage = row.Get("Imagem frasco", "Imagem");
        var bottleLinked = photos.FindLinkedPhoto(id, PhotoSlot.Bottle) is not null;
        if (!bottleLinked && bottleImage.Length == 0)
        {
            AddWarning(warnings, $"{where} ({name}): sem imagem do frasco; usando a ilustração padrão (associe uma foto em Catálogo > Fotos).");
        }
        else if (!bottleLinked)
        {
            CheckImage(bottleImage, $"{where} ({name}), imagem do frasco", warnings);
        }

        var boxImage = row.Get("Imagem caixa");
        if (boxImage.Length > 0 && photos.FindLinkedPhoto(id, PhotoSlot.Box) is null)
        {
            CheckImage(boxImage, $"{where} ({name}), imagem da caixa", warnings);
        }

        return new PerfumeRecord(
            id,
            name,
            row.Get("Marca"),
            gender.Value,
            SheetValueParser.ParseYesNo(row.Get("Destaque"), defaultValue: false),
            row.Get("Família olfativa", "Familia olfativa", "Família"),
            row.Get("Descrição", "Descricao"),
            row.Get("Concentração", "Concentracao"),
            row.Get("Fixação", "Fixacao", "Duração"),
            row.Get("Projeção", "Projecao"),
            ToCanonical(row.Get("Estações", "Estacoes"), PerfumeProfile.Seasons, $"{where} ({name}), Estações", warnings),
            ToCanonical(row.Get("Períodos", "Periodos", "Período do dia"), PerfumeProfile.TimesOfDay, $"{where} ({name}), Períodos", warnings),
            bottleImage.Length == 0 ? null : bottleImage,
            boxImage.Length == 0 ? null : boxImage,
            SheetValueParser.ParseList(row.Get("Notas de topo", "Notas de saída")),
            SheetValueParser.ParseList(row.Get("Notas de coração", "Notas de coracao", "Notas de corpo")),
            SheetValueParser.ParseList(row.Get("Notas de fundo", "Notas de base")),
            SheetValueParser.ParseList(row.Get("Ocasiões", "Ocasioes")),
            sizes);
    }

    /// <summary>Web links are not checked (the visitor's browser loads them); file names must match an uploaded photo or a sample image.</summary>
    private void CheckImage(string cell, string where, List<string> warnings)
    {
        if (!CatalogImageResolver.IsWebLink(cell) && imageResolver.Resolve(cell) is null)
        {
            AddWarning(warnings, $"{where}: a foto \"{cell}\" ainda não foi enviada em Catálogo > Fotos; até lá aparece a ilustração padrão.");
        }
    }

    private static List<string> ToCanonical(string cell, IReadOnlyList<ProfileOption> optionsList, string where, List<string> warnings)
    {
        var values = SheetValueParser.ParseList(cell);
        if (values.Any(value => AllKeywords.Contains(PerfumeProfile.Normalize(value))))
        {
            return optionsList.Select(option => option.Label).ToList();
        }

        var result = new List<string>();
        foreach (var value in values)
        {
            var option = optionsList.FirstOrDefault(candidate => PerfumeProfile.Normalize(candidate.Label) == PerfumeProfile.Normalize(value));
            if (option is null)
            {
                AddWarning(warnings, $"{where}: \"{value}\" não reconhecido (use {string.Join(", ", optionsList.Select(candidate => candidate.Label))}).");
            }
            else if (!result.Contains(option.Label))
            {
                result.Add(option.Label);
            }
        }

        return result;
    }

    private static void AddWarning(List<string> warnings, string message)
    {
        if (warnings.Count < MaxWarnings)
        {
            warnings.Add(message);
        }
    }

    private static CatalogReadResult Failure(string error, IReadOnlyList<string> warnings) => new([], warnings, error);
}
