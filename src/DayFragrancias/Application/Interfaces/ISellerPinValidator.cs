namespace DayFragrancias.Application.Interfaces;

/// <summary>Validates the PIN that unlocks the seller hub.</summary>
public interface ISellerPinValidator
{
    bool IsConfigured { get; }

    bool IsValid(string? pin);
}
