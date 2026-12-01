using DayFragrancias.Application.Dtos;
using DayFragrancias.Domain.Entities;

namespace DayFragrancias.Application.Interfaces;

public interface IPerfumeService
{
    Task<bool> AnyAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Perfume>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Perfume>> GetByGenderAsync(PerfumeGender gender, CancellationToken cancellationToken = default);

    Task<Perfume?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<int> CreateAsync(PerfumeInput input, ImageUpload bottleImage, ImageUpload? boxImage, CancellationToken cancellationToken = default);

    Task<bool> UpdateAsync(int id, PerfumeInput input, ImageUpload? bottleImage, ImageUpload? boxImage, bool removeBoxImage, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);
}
