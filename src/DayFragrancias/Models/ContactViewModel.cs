namespace DayFragrancias.Models;

public class ContactViewModel
{
    public string WhatsAppDigits { get; init; } = string.Empty;

    public string WhatsAppDisplay { get; init; } = string.Empty;

    public string InstagramHandle { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public bool HasWhatsApp => !string.IsNullOrEmpty(WhatsAppDigits);

    public bool HasInstagram => !string.IsNullOrEmpty(InstagramHandle);

    public bool HasEmail => !string.IsNullOrEmpty(Email);
}
