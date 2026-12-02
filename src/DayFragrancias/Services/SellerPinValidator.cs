using System.Security.Cryptography;
using System.Text;
using DayFragrancias.Application.Interfaces;

namespace DayFragrancias.Services;

/// <summary>Compares the typed PIN with the Seller:Pin setting (kept in user-secrets or environment variables).</summary>
public class SellerPinValidator(IConfiguration configuration) : ISellerPinValidator
{
    private const string PinKey = "Seller:Pin";

    private string ConfiguredPin => (configuration[PinKey] ?? string.Empty).Trim();

    public bool IsConfigured => ConfiguredPin.Length > 0;

    public bool IsValid(string? pin)
    {
        var expected = ConfiguredPin;
        if (expected.Length == 0 || string.IsNullOrWhiteSpace(pin))
        {
            return false;
        }

        var expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(expected));
        var typedHash = SHA256.HashData(Encoding.UTF8.GetBytes(pin.Trim()));

        return CryptographicOperations.FixedTimeEquals(expectedHash, typedHash);
    }
}
