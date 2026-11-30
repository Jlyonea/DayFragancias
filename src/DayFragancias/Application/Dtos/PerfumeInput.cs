using DayFragancias.Domain.Entities;

namespace DayFragancias.Application.Dtos;

public record PerfumeInput(
    string Name,
    PerfumeGender Gender,
    string OlfactoryFamily,
    string Description,
    decimal Price,
    string Concentration,
    string Longevity,
    IReadOnlyList<string> TopNotes,
    IReadOnlyList<string> HeartNotes,
    IReadOnlyList<string> BaseNotes,
    IReadOnlyList<string> Occasions);
