namespace DayFragrancias.Models;

public class CatalogViewModel
{
    public string Title { get; init; } = string.Empty;

    public string Subtitle { get; init; } = string.Empty;

    public string Theme { get; init; } = string.Empty;

    public IReadOnlyList<PerfumeViewModel> Perfumes { get; init; } = [];

    public IReadOnlyList<string> Brands { get; init; } = [];

    public IReadOnlyList<string> Families { get; init; } = [];

    public IReadOnlyDictionary<int, IReadOnlyList<PerfumeViewModel>> SimilarPerfumes { get; init; } =
        new Dictionary<int, IReadOnlyList<PerfumeViewModel>>();
}
