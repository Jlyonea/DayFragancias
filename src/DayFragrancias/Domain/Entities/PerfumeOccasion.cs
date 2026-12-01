namespace DayFragrancias.Domain.Entities;

public class PerfumeOccasion
{
    public int PerfumeId { get; set; }

    public Perfume Perfume { get; set; } = null!;

    public int OccasionId { get; set; }

    public Occasion Occasion { get; set; } = null!;
}
