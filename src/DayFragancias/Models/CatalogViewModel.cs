namespace DayFragancias.Models;

public class CatalogViewModel
{
    public string Title { get; init; } = string.Empty;

    public string Subtitle { get; init; } = string.Empty;

    public string Theme { get; init; } = string.Empty;

    public IReadOnlyList<PerfumeViewModel> Perfumes { get; init; } = [];
}
