using DayFragrancias.Domain.Entities;

namespace DayFragrancias.Application.Interfaces;

public interface IUserRepository
{
    Task<bool> AnyAsync(CancellationToken cancellationToken = default);

    Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);

    Task AddAsync(User user, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
