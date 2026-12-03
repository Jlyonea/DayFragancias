using DayFragrancias.Infrastructure.Catalog;

namespace DayFragrancias.Models;

/// <summary>/admin/catalogo: what is published and the spreadsheet upload form.</summary>
public sealed class CatalogAdminViewModel
{
    public int PerfumeCount { get; init; }

    public DateTimeOffset? PublishedAt { get; init; }

    public string? PublishedFileName { get; init; }

    public bool HasPrevious { get; init; }

    public DateTimeOffset? PreviousPublishedAt { get; init; }

    public string StoreName { get; init; } = string.Empty;

    public string? StoreError { get; init; }

    public int PhotoCount { get; init; }

    public int MissingPhotoCount { get; init; }

    public string? Message { get; init; }

    public bool MessageIsError { get; init; }

    public string? UploadError { get; init; }

    public IReadOnlyList<string> UploadWarnings { get; init; } = [];
}

/// <summary>Result of reading an uploaded spreadsheet, shown before publishing.</summary>
public sealed class CatalogPreviewViewModel
{
    public required string DraftId { get; init; }

    public required string FileName { get; init; }

    public int PerfumeCount { get; init; }

    public int UnchangedCount { get; init; }

    public bool IsFirstPublication { get; init; }

    public IReadOnlyList<CatalogChange> Changes { get; init; } = [];

    public IReadOnlyList<string> Warnings { get; init; } = [];
}

/// <summary>/admin/catalogo/fotos: uploaded photos with the perfume each one is linked to, and the file names the spreadsheet refers to without a photo.</summary>
public sealed class CatalogPhotosViewModel
{
    public IReadOnlyList<CatalogPhotoItem> Photos { get; init; } = [];

    public IReadOnlyList<CatalogMissingPhoto> Missing { get; init; } = [];

    /// <summary>Perfume names offered in the product field ("Name — Brand").</summary>
    public IReadOnlyList<string> Products { get; init; } = [];

    public string? StoreError { get; init; }

    public string? Message { get; init; }

    public bool MessageIsError { get; init; }
}

public sealed record CatalogPhotoItem(
    string Name,
    string Url,
    long Size,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<string> UsedBy,
    string? LinkedProduct,
    PhotoSlot LinkedSlot);

public sealed record CatalogMissingPhoto(string FileName, IReadOnlyList<string> UsedBy);

/// <summary>One row of the photo links form; an empty product removes the link.</summary>
public sealed class CatalogPhotoLinkInput
{
    public string? Photo { get; set; }

    public string? Product { get; set; }

    public PhotoSlot Slot { get; set; }
}
