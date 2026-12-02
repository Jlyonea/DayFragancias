using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DayFragrancias.Domain.Entities;
using DayFragrancias.Models;
using Microsoft.Extensions.Options;

namespace DayFragrancias.Infrastructure.Catalog;

/// <summary>
/// Reads the "Perfumes" and "Tamanhos" tabs (local .xlsx file or Google spreadsheet exported as CSV), copies the product images to the local cache
/// and writes Data/sheet-cache/perfumes.json, which <see cref="JsonPerfumeCatalog"/> reloads on change. A failed sync keeps the previous data.
/// </summary>
public sealed class GoogleSheetCatalogSync(
    IHttpClientFactory httpClientFactory,
    IOptionsMonitor<CatalogSheetOptions> options,
    IWebHostEnvironment environment,
    CatalogSyncStatus status,
    ILogger<GoogleSheetCatalogSync> logger)
{
    public const string HttpClientName = "catalog-sheet";

    private const int MaxImageBytes = 15 * 1024 * 1024;
    private const int MaxWarnings = 60;
    private const string DriveThumbnailUrl = "https://drive.google.com/thumbnail?id={0}&sz=w1600";
    private const string DriveDownloadUrl = "https://drive.google.com/uc?export=download&id={0}";

    private static readonly Dictionary<string, string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg",
        ["image/jpg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp",
        ["image/gif"] = ".gif",
        ["image/avif"] = ".avif",
        ["image/svg+xml"] = ".svg"
    };

    private static readonly HashSet<string> AllKeywords = new(StringComparer.Ordinal) { "todas", "todos", "ambos", "qualquer" };

    private static readonly HashSet<string> LocalImageExtensions = new(ImageExtensions.Values.Append(".jpeg"), StringComparer.OrdinalIgnoreCase);

    private const string PerfumesTab = "Perfumes";
    private const string SizesTab = "Tamanhos";

    private readonly SemaphoreSlim _gate = new(1, 1);

    public bool IsConfigured => options.CurrentValue.IsConfigured;

    public async Task<CatalogSyncResult> SyncAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var result = await RunAsync(cancellationToken);
            status.Report(result);
            if (result.Succeeded)
            {
                logger.LogInformation("Spreadsheet sync finished: {Count} perfumes, {Warnings} warnings.", result.PerfumeCount, result.Warnings.Count);
            }
            else
            {
                logger.LogWarning("Spreadsheet sync failed: {Error}", result.Error);
            }

            return result;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<CatalogSyncResult> RunAsync(CancellationToken cancellationToken)
    {
        var settings = options.CurrentValue;
        var warnings = new List<string>();
        if (!settings.IsConfigured)
        {
            return Failure("A planilha não está configurada (Catalog:Sheet:LocalPath, ou PerfumesUrl e SizesUrl).", warnings);
        }

        var client = httpClientFactory.CreateClient(HttpClientName);
        CsvTable perfumesTable;
        CsvTable sizesTable;
        string? localImagesFolder = null;
        if (settings.UsesLocalFile)
        {
            var filePath = settings.GetLocalFilePath(environment.ContentRootPath);
            if (!File.Exists(filePath))
            {
                return Failure($"Arquivo da planilha não encontrado: {filePath}", warnings);
            }

            try
            {
                var tables = XlsxWorkbook.ReadTables(filePath, PerfumesTab, SizesTab);
                perfumesTable = tables[PerfumesTab];
                sizesTable = tables[SizesTab];
            }
            catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                return Failure(exception is InvalidDataException ? exception.Message : $"Não foi possível abrir o arquivo {Path.GetFileName(filePath)}: {exception.Message}", warnings);
            }

            localImagesFolder = Path.GetDirectoryName(filePath);
        }
        else
        {
            try
            {
                perfumesTable = CsvTable.Parse(await DownloadCsvAsync(client, settings.PerfumesUrl!, "Perfumes", cancellationToken));
                sizesTable = CsvTable.Parse(await DownloadCsvAsync(client, settings.SizesUrl!, "Tamanhos", cancellationToken));
            }
            catch (Exception exception) when (exception is HttpRequestException or InvalidDataException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
            {
                return Failure(exception.Message, warnings);
            }
        }

        if (!perfumesTable.HasColumn("Nome") || !perfumesTable.HasColumn("ID"))
        {
            return Failure("A aba Perfumes não tem as colunas \"ID\" e \"Nome\". Confira se o link aponta para a aba certa.", warnings);
        }

        if (!sizesTable.HasColumn("Tamanho") || !sizesTable.HasColumn("Preço"))
        {
            return Failure("A aba Tamanhos não tem as colunas \"Tamanho\" e \"Preço\". Confira se o link aponta para a aba certa.", warnings);
        }

        var sizesByPerfume = ReadSizes(sizesTable, warnings);
        var imagesDirectory = CatalogSheetOptions.GetImagesDirectory(environment.ContentRootPath);
        Directory.CreateDirectory(imagesDirectory);
        var usedImages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var records = new List<PerfumeRecord>();
        var seenIds = new HashSet<int>();
        foreach (var row in perfumesTable.Rows)
        {
            var record = await ReadPerfumeAsync(row, sizesByPerfume, seenIds, client, imagesDirectory, localImagesFolder, usedImages, warnings, cancellationToken);
            if (record is not null)
            {
                records.Add(record);
            }
        }

        foreach (var orphanId in sizesByPerfume.Keys.Where(id => !seenIds.Contains(id)))
        {
            AddWarning(warnings, $"Tamanhos: o ID de perfume {orphanId} não existe na aba Perfumes.");
        }

        if (records.Count == 0)
        {
            return Failure("Nenhum perfume válido foi encontrado na planilha. O catálogo anterior foi mantido.", warnings);
        }

        await WriteCacheAsync(records, cancellationToken);
        DeleteUnusedImages(imagesDirectory, usedImages);
        return new CatalogSyncResult(true, DateTimeOffset.Now, records.Count, warnings, null);
    }

    private static async Task<string> DownloadCsvAsync(HttpClient client, string url, string tabName, CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync(SheetValueParser.ToCsvUrl(url), cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Não foi possível baixar a aba {tabName} (HTTP {(int)response.StatusCode}). Confira o link e se a planilha está compartilhada como \"Qualquer pessoa com o link\".");
        }

        if (response.Content.Headers.ContentType?.MediaType?.Contains("html", StringComparison.OrdinalIgnoreCase) == true)
        {
            throw new InvalidDataException($"A aba {tabName} retornou uma página em vez de dados. Compartilhe a planilha como \"Qualquer pessoa com o link\" (Leitor).");
        }

        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        return Encoding.UTF8.GetString(bytes);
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

    private async Task<PerfumeRecord?> ReadPerfumeAsync(
        CsvRow row,
        Dictionary<int, List<SizeRecord>> sizesByPerfume,
        HashSet<int> seenIds,
        HttpClient client,
        string imagesDirectory,
        string? localImagesFolder,
        HashSet<string> usedImages,
        List<string> warnings,
        CancellationToken cancellationToken)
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

        var bottleImage = await ResolveImageAsync(row.Get("Imagem frasco", "Imagem"), $"{where} ({name}), imagem do frasco", client, imagesDirectory, localImagesFolder, usedImages, warnings, cancellationToken);
        if (bottleImage is null)
        {
            bottleImage = gender == PerfumeGender.Female ? "~/images/perfumes/female-1.svg" : "~/images/perfumes/male-1.svg";
            AddWarning(warnings, $"{where} ({name}): sem imagem do frasco; usando a ilustração padrão.");
        }

        var boxImage = await ResolveImageAsync(row.Get("Imagem caixa"), $"{where} ({name}), imagem da caixa", client, imagesDirectory, localImagesFolder, usedImages, warnings, cancellationToken);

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
            bottleImage,
            boxImage,
            SheetValueParser.ParseList(row.Get("Notas de topo", "Notas de saída")),
            SheetValueParser.ParseList(row.Get("Notas de coração", "Notas de coracao", "Notas de corpo")),
            SheetValueParser.ParseList(row.Get("Notas de fundo", "Notas de base")),
            SheetValueParser.ParseList(row.Get("Ocasiões", "Ocasioes")),
            sizes);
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

    /// <summary>
    /// Returns the app-relative path of the image: Drive/web images are downloaded to the local cache once; file names come from
    /// wwwroot/images/perfumes or, for a local spreadsheet, from paths relative to the spreadsheet folder (copied to the cache).
    /// </summary>
    private async Task<string?> ResolveImageAsync(
        string cell,
        string where,
        HttpClient client,
        string imagesDirectory,
        string? localImagesFolder,
        HashSet<string> usedImages,
        List<string> warnings,
        CancellationToken cancellationToken)
    {
        if (cell.Length == 0)
        {
            return null;
        }

        if (!Uri.TryCreate(cell, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            var localImage = LocalImagePath(cell) ?? CopyLocalImage(cell, localImagesFolder, imagesDirectory, usedImages);
            if (localImage is null)
            {
                AddWarning(warnings, localImagesFolder is null
                    ? $"{where}: arquivo \"{cell}\" não encontrado em wwwroot."
                    : $"{where}: arquivo \"{cell}\" não encontrado em wwwroot/images/perfumes nem na pasta da planilha.");
            }

            return localImage;
        }

        var driveId = SheetValueParser.GetDriveFileId(cell);
        var baseName = driveId is not null ? $"drive-{driveId}" : $"web-{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(cell)))[..20].ToLowerInvariant()}";
        var cached = Directory.EnumerateFiles(imagesDirectory, baseName + ".*").FirstOrDefault(file => !file.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase));
        if (cached is null)
        {
            string[] sources = driveId is not null
                ? [string.Format(DriveThumbnailUrl, driveId), string.Format(DriveDownloadUrl, driveId)]
                : [cell];

            foreach (var source in sources)
            {
                cached = await TryDownloadImageAsync(client, source, imagesDirectory, baseName, cancellationToken);
                if (cached is not null)
                {
                    break;
                }
            }
        }

        if (cached is null)
        {
            AddWarning(warnings, $"{where}: não foi possível baixar a imagem. Compartilhe o arquivo como \"Qualquer pessoa com o link\".");
            return null;
        }

        var fileName = Path.GetFileName(cached);
        usedImages.Add(fileName);
        return $"~{CatalogSheetOptions.ImagesRequestPath}/{fileName}";
    }

    private string? LocalImagePath(string cell)
    {
        var path = cell.Replace('\\', '/');
        if (!path.StartsWith("~/", StringComparison.Ordinal))
        {
            path = path.StartsWith('/') ? "~" + path : "~/images/perfumes/" + path;
        }

        var physicalPath = Path.Combine(environment.WebRootPath ?? string.Empty, path[2..].Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(physicalPath) ? path : null;
    }

    /// <summary>Copies an image file referenced by the local spreadsheet into the cache; the name changes when the file changes.</summary>
    private string? CopyLocalImage(string cell, string? sourceFolder, string imagesDirectory, HashSet<string> usedImages)
    {
        if (sourceFolder is null)
        {
            return null;
        }

        try
        {
            var sourcePath = Path.GetFullPath(Path.Combine(sourceFolder, cell));
            var extension = Path.GetExtension(sourcePath).ToLowerInvariant();
            var source = new FileInfo(sourcePath);
            if (!LocalImageExtensions.Contains(extension) || !source.Exists || source.Length == 0 || source.Length > MaxImageBytes)
            {
                return null;
            }

            var stamp = $"{sourcePath}|{source.Length}|{source.LastWriteTimeUtc.Ticks}";
            var fileName = $"local-{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(stamp)))[..20].ToLowerInvariant()}{extension}";
            var target = Path.Combine(imagesDirectory, fileName);
            if (!File.Exists(target))
            {
                File.Copy(sourcePath, target, overwrite: true);
            }

            usedImages.Add(fileName);
            return $"~{CatalogSheetOptions.ImagesRequestPath}/{fileName}";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            logger.LogWarning(exception, "Could not copy local image {Cell}.", cell);
            return null;
        }
    }

    private async Task<string?> TryDownloadImageAsync(HttpClient client, string url, string directory, string baseName, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            var mediaType = response.Content.Headers.ContentType?.MediaType ?? string.Empty;
            if (!response.IsSuccessStatusCode || !ImageExtensions.TryGetValue(mediaType, out var extension)
                || response.Content.Headers.ContentLength > MaxImageBytes)
            {
                return null;
            }

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            if (bytes.Length == 0 || bytes.Length > MaxImageBytes)
            {
                return null;
            }

            var target = Path.Combine(directory, baseName + extension);
            var temporary = target + ".tmp";
            await File.WriteAllBytesAsync(temporary, bytes, cancellationToken);
            File.Move(temporary, target, overwrite: true);
            return target;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Image download failed for {Url}.", url);
            return null;
        }
    }

    private async Task WriteCacheAsync(List<PerfumeRecord> records, CancellationToken cancellationToken)
    {
        var target = CatalogSheetOptions.GetCacheFilePath(environment.ContentRootPath);
        var temporary = target + ".tmp";
        await using (var stream = File.Create(temporary))
        {
            await JsonSerializer.SerializeAsync(stream, records, CatalogJson.Options, cancellationToken);
        }

        File.Move(temporary, target, overwrite: true);
    }

    private void DeleteUnusedImages(string directory, HashSet<string> usedImages)
    {
        foreach (var file in Directory.EnumerateFiles(directory))
        {
            if (usedImages.Contains(Path.GetFileName(file)))
            {
                continue;
            }

            try
            {
                File.Delete(file);
            }
            catch (IOException exception)
            {
                logger.LogDebug(exception, "Could not delete unused image {File}.", file);
            }
        }
    }

    private static void AddWarning(List<string> warnings, string message)
    {
        if (warnings.Count < MaxWarnings)
        {
            warnings.Add(message);
        }
    }

    private static CatalogSyncResult Failure(string error, IReadOnlyList<string> warnings) =>
        new(false, DateTimeOffset.Now, 0, warnings, error);
}
