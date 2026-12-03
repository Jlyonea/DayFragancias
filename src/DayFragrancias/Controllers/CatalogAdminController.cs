using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using DayFragrancias.Application.Interfaces;
using DayFragrancias.Infrastructure.Catalog;
using DayFragrancias.Infrastructure.Catalog.Storage;
using DayFragrancias.Models;
using DayFragrancias.Services;

namespace DayFragrancias.Controllers;

/// <summary>/admin/catalogo: the seller uploads the spreadsheet (preview, publish, undo) and the product photos.</summary>
[Authorize]
[Route("admin/catalogo")]
public partial class CatalogAdminController(
    IPerfumeCatalog catalog,
    CatalogPublisher publisher,
    CatalogPhotoLibrary photos,
    CatalogImageResolver imageResolver,
    ILogger<CatalogAdminController> logger) : Controller
{
    private const long MaxSpreadsheetBytes = 10 * 1024 * 1024;
    private const long MaxPhotoRequestBytes = ImageFileValidator.MaxFileSizeBytes + 512 * 1024;
    private const string MessageKey = "CatalogMessage";
    private const string MessageIsErrorKey = "CatalogMessageIsError";

    [HttpGet("")]
    public IActionResult Index() => View(BuildIndexModel());

    [HttpPost("previa")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxSpreadsheetBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxSpreadsheetBytes)]
    public async Task<IActionResult> Preview(IFormFile? spreadsheet)
    {
        if (spreadsheet is null || spreadsheet.Length == 0)
        {
            return View(nameof(Index), BuildIndexModel(uploadError: "Escolha o arquivo .xlsx da planilha."));
        }

        if (!string.Equals(Path.GetExtension(spreadsheet.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return View(nameof(Index), BuildIndexModel(uploadError: "O arquivo deve ser uma planilha .xlsx (no Excel: Salvar como > Pasta de Trabalho do Excel)."));
        }

        CatalogDraftResult result;

        // The zip reader seeks around the file; the request stream does not support that reliably, so the upload is buffered first.
        using (var buffer = new MemoryStream((int)Math.Min(spreadsheet.Length, MaxSpreadsheetBytes)))
        {
            await spreadsheet.CopyToAsync(buffer, HttpContext.RequestAborted);
            buffer.Position = 0;
            result = await publisher.CreateDraftAsync(buffer, spreadsheet.FileName, HttpContext.RequestAborted);
        }

        if (result.Error is not null || result.Draft is null || result.DraftId is null)
        {
            return View(nameof(Index), BuildIndexModel(uploadError: result.Error ?? "Não foi possível ler a planilha.", uploadWarnings: result.Warnings));
        }

        return View(new CatalogPreviewViewModel
        {
            DraftId = result.DraftId,
            FileName = result.Draft.FileName,
            PerfumeCount = result.Draft.Perfumes.Count,
            UnchangedCount = result.UnchangedCount,
            IsFirstPublication = result.IsFirstPublication,
            Changes = result.Changes,
            Warnings = result.Warnings
        });
    }

    [HttpPost("publicar")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(string? draftId)
    {
        var result = await publisher.PublishAsync(draftId ?? string.Empty, HttpContext.RequestAborted);
        SetMessage(result);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("desfazer")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Undo()
    {
        SetMessage(await publisher.UndoAsync(HttpContext.RequestAborted));
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("fotos")]
    public IActionResult Photos()
    {
        var products = GetProducts();
        var usage = GetPhotoUsage(out var missing);
        var model = new CatalogPhotosViewModel
        {
            Photos = photos.GetAll()
                .Select(photo =>
                {
                    var link = photos.GetLink(photo.Name);
                    return new CatalogPhotoItem(
                        photo.Name,
                        photos.FindUrl(photo.Name) ?? photos.GetUrl(photo.Name),
                        photo.Size,
                        photo.UpdatedAt,
                        usage.TryGetValue(photo.Name, out var usedBy) ? usedBy : [],
                        link is null ? null : DescribeProduct(products, link.PerfumeId),
                        link?.Slot ?? PhotoSlot.Bottle);
                })
                .ToList(),
            Missing = missing,
            Products = products.Select(product => product.Label).ToList(),
            StoreError = photos.LoadError,
            Message = TempData[MessageKey] as string,
            MessageIsError = TempData[MessageIsErrorKey] as bool? ?? false
        };

        return View(model);
    }

    /// <summary>Saves the perfume chosen for each photo; rows whose product is not found keep their previous link.</summary>
    [HttpPost("fotos/associar")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LinkPhotos(List<CatalogPhotoLinkInput>? links)
    {
        var existing = photos.GetAll().Select(photo => photo.Name).ToHashSet(StringComparer.Ordinal);
        var products = GetProducts();
        var changedPhotos = new List<string>();
        var newLinks = new List<PhotoLink>();
        var problems = new List<string>();

        foreach (var input in links ?? [])
        {
            if (input.Photo is null || !existing.Contains(input.Photo) || !Enum.IsDefined(input.Slot))
            {
                continue;
            }

            var current = photos.GetLink(input.Photo);
            var text = input.Product?.Trim() ?? string.Empty;
            if (text.Length == 0)
            {
                if (current is not null)
                {
                    changedPhotos.Add(input.Photo);
                }

                continue;
            }

            var perfumeId = FindProduct(products, text);
            if (perfumeId is null)
            {
                problems.Add($"{input.Photo}: produto \"{text}\" não encontrado; escolha um nome da lista.");
                continue;
            }

            var link = new PhotoLink(input.Photo, perfumeId.Value, input.Slot);
            if (link != current)
            {
                changedPhotos.Add(input.Photo);
                newLinks.Add(link);
            }
        }

        var notes = new List<string>();
        if (changedPhotos.Count > 0)
        {
            try
            {
                var unlinked = await photos.SaveLinksAsync(changedPhotos, newLinks, HttpContext.RequestAborted);
                notes.Add(changedPhotos.Count == 1 ? "1 associação salva." : $"{changedPhotos.Count} associações salvas.");
                notes.AddRange(unlinked.Select(old =>
                    $"A foto {old.Photo} deixou de ser {(old.Slot == PhotoSlot.Box ? "a caixa" : "o frasco")} de {DescribeProduct(products, old.PerfumeId)} (cada perfume tem uma foto de frasco e uma de caixa)."));
            }
            catch (CatalogStoreException exception)
            {
                SetMessage(new CatalogOperationResult(false, exception.Message));
                return RedirectToAction(nameof(Photos));
            }
        }
        else if (problems.Count == 0)
        {
            notes.Add("Nenhuma associação foi alterada.");
        }

        SetMessage(new CatalogOperationResult(problems.Count == 0, string.Join(" ", notes.Concat(problems))));
        return RedirectToAction(nameof(Photos));
    }

    /// <summary>One photo per request (the page sends them one by one, already reduced in the browser).</summary>
    [HttpPost("fotos")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxPhotoRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxPhotoRequestBytes)]
    public async Task<IActionResult> UploadPhoto(IFormFile? photo)
    {
        if (photo is null || photo.Length == 0)
        {
            return BadRequest(new { ok = false, message = "Nenhum arquivo recebido." });
        }

        if (photo.Length > ImageFileValidator.MaxFileSizeBytes)
        {
            return BadRequest(new { ok = false, message = "A imagem deve ter no máximo 5 MB." });
        }

        try
        {
            using var buffer = new MemoryStream((int)photo.Length);
            await photo.CopyToAsync(buffer, HttpContext.RequestAborted);
            var name = await photos.UploadAsync(photo.FileName, buffer.ToArray(), HttpContext.RequestAborted);
            return Json(new { ok = true, name, message = $"Enviada como {name}" });
        }
        catch (CatalogStoreException exception)
        {
            logger.LogWarning("Photo upload rejected for {FileName}: {Reason}", photo.FileName, exception.Message);
            return BadRequest(new { ok = false, message = exception.Message });
        }
    }

    [HttpPost("fotos/excluir")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePhoto(string? name)
    {
        try
        {
            var deleted = !string.IsNullOrWhiteSpace(name) && await photos.DeleteAsync(name, HttpContext.RequestAborted);
            SetMessage(new CatalogOperationResult(deleted, deleted ? $"Foto {name} excluída." : "Foto não encontrada."));
        }
        catch (CatalogStoreException exception)
        {
            SetMessage(new CatalogOperationResult(false, exception.Message));
        }

        return RedirectToAction(nameof(Photos));
    }

    private CatalogAdminViewModel BuildIndexModel(string? uploadError = null, IReadOnlyList<string>? uploadWarnings = null)
    {
        GetPhotoUsage(out var missing);
        return new CatalogAdminViewModel
        {
            PerfumeCount = catalog.GetAll().Count,
            PublishedAt = publisher.PublishedAt,
            PublishedFileName = publisher.PublishedFileName,
            HasPrevious = publisher.HasPrevious,
            PreviousPublishedAt = publisher.PreviousPublishedAt,
            StoreName = publisher.StoreName,
            StoreError = publisher.LastError ?? photos.LoadError,
            PhotoCount = photos.GetAll().Count,
            MissingPhotoCount = missing.Count,
            Message = TempData[MessageKey] as string,
            MessageIsError = TempData[MessageIsErrorKey] as bool? ?? false,
            UploadError = uploadError,
            UploadWarnings = uploadWarnings ?? []
        };
    }

    /// <summary>Perfumes using each uploaded photo (linked or named in the spreadsheet), and the file names typed in the spreadsheet that have no photo yet.</summary>
    private Dictionary<string, IReadOnlyList<string>> GetPhotoUsage(out IReadOnlyList<CatalogMissingPhoto> missing)
    {
        var used = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var notFound = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var record in publisher.ReadShownRecords())
        {
            foreach (var (cell, slot) in new[] { (record.BottleImagePath, PhotoSlot.Bottle), (record.BoxImagePath, PhotoSlot.Box) })
            {
                var usedBy = slot == PhotoSlot.Box ? $"{record.Name} (caixa)" : record.Name;
                if (photos.FindLinkedPhoto(record.Id, slot) is { } linked)
                {
                    AddUsage(used, linked, usedBy);
                    continue;
                }

                if (string.IsNullOrWhiteSpace(cell) || CatalogImageResolver.IsWebLink(cell))
                {
                    continue;
                }

                if (photos.FindFileName(cell) is { } fileName)
                {
                    AddUsage(used, fileName, usedBy);
                }
                else if (imageResolver.Resolve(cell) is null)
                {
                    AddUsage(notFound, cell.Trim(), usedBy);
                }
            }
        }

        missing = notFound
            .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .Select(pair => new CatalogMissingPhoto(pair.Key, pair.Value))
            .ToList();
        return used.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<string>)pair.Value, StringComparer.Ordinal);
    }

    private static void AddUsage(Dictionary<string, List<string>> usage, string key, string perfumeName)
    {
        if (!usage.TryGetValue(key, out var names))
        {
            usage[key] = names = [];
        }

        if (!names.Contains(perfumeName))
        {
            names.Add(perfumeName);
        }
    }

    private void SetMessage(CatalogOperationResult result)
    {
        TempData[MessageKey] = result.Message;
        TempData[MessageIsErrorKey] = !result.Succeeded;
    }

    /// <summary>Perfumes shown on the site, labeled "Name — Brand" (plus the ID when two labels are the same).</summary>
    private List<ProductOption> GetProducts()
    {
        var options = catalog.GetAll()
            .Select(perfume => new ProductOption(
                perfume.Id,
                perfume.Name,
                string.IsNullOrWhiteSpace(perfume.Brand) ? perfume.Name : $"{perfume.Name} — {perfume.Brand}"))
            .ToList();
        var repeated = options
            .GroupBy(option => ProductKey(option.Label))
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(StringComparer.Ordinal);

        return options
            .Select(option => repeated.Contains(ProductKey(option.Label)) ? option with { Label = $"{option.Label} (ID {option.Id})" } : option)
            .OrderBy(option => option.Label, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>Accepts the label from the list, the perfume name alone when only one perfume has it, or "ID 12".</summary>
    private static int? FindProduct(IReadOnlyList<ProductOption> products, string text)
    {
        var key = ProductKey(text);
        if (products.FirstOrDefault(product => ProductKey(product.Label) == key) is { } byLabel)
        {
            return byLabel.Id;
        }

        var byName = products.Where(product => ProductKey(product.Name) == key).Take(2).ToList();
        if (byName.Count == 1)
        {
            return byName[0].Id;
        }

        var idMatch = ProductIdPattern().Match(text);
        return idMatch.Success && int.TryParse(idMatch.Groups[1].Value, out var id) && id > 0 ? id : null;
    }

    private static string DescribeProduct(IReadOnlyList<ProductOption> products, int perfumeId) =>
        products.FirstOrDefault(product => product.Id == perfumeId)?.Label ?? $"ID {perfumeId} (fora do catálogo publicado)";

    /// <summary>Case, accents, dash style and repeated spaces do not matter when matching what was typed.</summary>
    private static string ProductKey(string text) =>
        string.Join(' ', PerfumeProfile.Normalize(text).Replace('—', '-').Replace('–', '-').Split(' ', StringSplitOptions.RemoveEmptyEntries));

    [GeneratedRegex(@"\bID\s*(\d+)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ProductIdPattern();

    private sealed record ProductOption(int Id, string Name, string Label);
}
