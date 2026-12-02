namespace DayFragrancias.Domain.Entities;

public class Perfume
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public PerfumeGender Gender { get; set; }

    public string OlfactoryFamily { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public decimal Price { get; set; }

    public string Concentration { get; set; } = string.Empty;

    public string Longevity { get; set; } = string.Empty;

    public string Projection { get; set; } = string.Empty;

    /// <summary>Comma-separated seasons (e.g. "Outono, Inverno").</summary>
    public string Seasons { get; set; } = string.Empty;

    /// <summary>Comma-separated times of day (e.g. "Dia, Noite").</summary>
    public string TimesOfDay { get; set; } = string.Empty;

    public string BottleImagePath { get; set; } = string.Empty;

    public string? BoxImagePath { get; set; }

    public DateTime CreatedAt { get; set; }

    public List<PerfumeNote> Notes { get; set; } = [];

    public List<PerfumeOccasion> Occasions { get; set; } = [];
}
