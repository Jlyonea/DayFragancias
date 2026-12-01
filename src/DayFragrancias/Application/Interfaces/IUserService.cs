using DayFragrancias.Domain.Entities;

namespace DayFragrancias.Application.Interfaces;

public interface IUserService
{
    Task<User?> ValidateCredentialsAsync(string email, string password, CancellationToken cancellationToken = default);

    Task EnsureAdminAsync(string? email, string? password, CancellationToken cancellationToken = default);
}
