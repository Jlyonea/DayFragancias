using DayFragrancias.Domain.Entities;

namespace DayFragrancias.Application.Dtos;

public record PerfumeInput(
    string Name,
    PerfumeGender Gender,
    string OlfactoryFamily,
    string Description,
    decimal Price,
    string Concentration,
    string Longevity,
    string Projection,
    IReadOnlyList<string> Seasons,
    IReadOnlyList<string> TimesOfDay,
    IReadOnlyList<string> TopNotes,
    IReadOnlyList<string> HeartNotes,
    IReadOnlyList<string> BaseNotes,
    IReadOnlyList<string> Occasions);
