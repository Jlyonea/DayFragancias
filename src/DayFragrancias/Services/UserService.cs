using DayFragrancias.Application.Interfaces;
using DayFragrancias.Domain.Entities;
using Microsoft.AspNetCore.Identity;

namespace DayFragrancias.Services;

public class UserService(
    IUserRepository userRepository,
    IPasswordHasher<User> passwordHasher,
    ILogger<UserService> logger) : IUserService
{
    public async Task<User?> ValidateCredentialsAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var user = await userRepository.GetByEmailAsync(NormalizeEmail(email), cancellationToken);
        if (user is null)
        {
            return null;
        }

        var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (result == PasswordVerificationResult.Failed)
        {
            return null;
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, password);
            await userRepository.SaveChangesAsync(cancellationToken);
        }

        return user;
    }

    public async Task EnsureAdminAsync(string? email, string? password, CancellationToken cancellationToken = default)
    {
        if (await userRepository.AnyAsync(cancellationToken))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("No admin user exists. Set Admin:Email and Admin:Password in user-secrets to create the first admin.");
            return;
        }

        var user = new User
        {
            Email = NormalizeEmail(email),
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = passwordHasher.HashPassword(user, password);

        await userRepository.AddAsync(user, cancellationToken);
        await userRepository.SaveChangesAsync(cancellationToken);
        logger.LogInformation("First admin user created.");
    }

    private static string NormalizeEmail(string email) =>
        email.Trim().ToLowerInvariant();
}
