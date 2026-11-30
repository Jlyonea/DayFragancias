namespace DayFragancias.Models;

public class PerfumeViewModel
{
    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string OlfactoryFamily { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public decimal Price { get; init; }

    public string BottleImagePath { get; init; } = string.Empty;

    public string? BoxImagePath { get; init; }

    public string Concentration { get; init; } = string.Empty;

    public string Longevity { get; init; } = string.Empty;

    public IReadOnlyList<string> TopNotes { get; init; } = [];

    public IReadOnlyList<string> HeartNotes { get; init; } = [];

    public IReadOnlyList<string> BaseNotes { get; init; } = [];

    public IReadOnlyList<string> Occasions { get; init; } = [];
}
