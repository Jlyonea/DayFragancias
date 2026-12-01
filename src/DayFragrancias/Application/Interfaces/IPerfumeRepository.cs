using DayFragrancias.Domain.Entities;

namespace DayFragrancias.Application.Interfaces;

public interface IPerfumeRepository
{
    Task<bool> AnyAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Perfume>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Perfume>> GetByGenderAsync(PerfumeGender gender, CancellationToken cancellationToken = default);

    Task<Perfume?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Note>> GetNotesByNamesAsync(IReadOnlyCollection<string> names, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Occasion>> GetOccasionsByNamesAsync(IReadOnlyCollection<string> names, CancellationToken cancellationToken = default);

    Task AddAsync(Perfume perfume, CancellationToken cancellationToken = default);

    void Remove(Perfume perfume);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
