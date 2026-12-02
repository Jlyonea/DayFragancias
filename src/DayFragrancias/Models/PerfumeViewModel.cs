using DayFragrancias.Domain.Entities;

namespace DayFragrancias.Models;

public class PerfumeViewModel
{
    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string Brand { get; init; } = string.Empty;

    public PerfumeGender Gender { get; init; }

    public string GenderLabel => Gender == PerfumeGender.Female ? "Feminino" : "Masculino";

    public bool IsFeatured { get; init; }

    public string OlfactoryFamily { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public IReadOnlyList<PerfumeSizeViewModel> Sizes { get; init; } = [];

    public decimal Price => Sizes.Count > 0 ? Sizes.Min(size => size.Price) : 0m;

    public bool HasMultiplePrices => Sizes.Select(size => size.Price).Distinct().Count() > 1;

    public bool IsAvailable => Sizes.Any(size => size.IsAvailable);

    public bool IsLowStock => IsAvailable && Sizes.Where(size => size.IsAvailable).All(size => size.IsLowStock);

    public PerfumeSizeViewModel? DefaultSize => Sizes.FirstOrDefault(size => size.IsAvailable) ?? Sizes.FirstOrDefault();

    public string BottleImagePath { get; init; } = string.Empty;

    public string? BoxImagePath { get; init; }

    public string Concentration { get; init; } = string.Empty;

    public string Longevity { get; init; } = string.Empty;

    public string Projection { get; init; } = string.Empty;

    public IReadOnlyList<string> Seasons { get; init; } = [];

    public IReadOnlyList<string> TimesOfDay { get; init; } = [];

    public IReadOnlyList<string> TopNotes { get; init; } = [];

    public IReadOnlyList<string> HeartNotes { get; init; } = [];

    public IReadOnlyList<string> BaseNotes { get; init; } = [];

    public IReadOnlyList<string> Occasions { get; init; } = [];
}
