namespace DayFragrancias.Models;

public class HomeViewModel
{
    public IReadOnlyList<PerfumeViewModel> FeaturedMalePerfumes { get; init; } = [];

    public IReadOnlyList<PerfumeViewModel> FeaturedFemalePerfumes { get; init; } = [];
}
