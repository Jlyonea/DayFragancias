using DayFragrancias.Application.Dtos;

namespace DayFragrancias.Services;

public static class ImageFileValidator
{
    public const long MaxFileSizeBytes = 5 * 1024 * 1024;

    public const string AcceptAttribute = ".jpg,.jpeg,.png,.webp";

    private static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png", ".webp"];

    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static readonly byte[] RiffSignature = "RIFF"u8.ToArray();

    private static readonly byte[] WebpSignature = "WEBP"u8.ToArray();

    /// <summary>Returns an error message, or null when the image is valid. Rewinds the stream when possible.</summary>
    public static async Task<string?> ValidateAsync(ImageUpload image, CancellationToken cancellationToken = default)
    {
        if (image.Length <= 0)
        {
            return "O arquivo está vazio.";
        }

        if (image.Length > MaxFileSizeBytes)
        {
            return "A imagem deve ter no máximo 5 MB.";
        }

        var extension = GetExtension(image.FileName);
        if (!AllowedExtensions.Contains(extension))
        {
            return "Formato inválido. Use JPG, PNG ou WEBP.";
        }

        var header = new byte[12];
        var bytesRead = await image.Content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
        if (image.Content.CanSeek)
        {
            image.Content.Position = 0;
        }

        if (!HasValidSignature(extension, header.AsSpan(0, bytesRead)))
        {
            return "O conteúdo do arquivo não corresponde a uma imagem JPG, PNG ou WEBP.";
        }

        return null;
    }

    public static string GetExtension(string fileName) =>
        Path.GetExtension(fileName).ToLowerInvariant();

    private static bool HasValidSignature(string extension, ReadOnlySpan<byte> header) =>
        extension switch
        {
            ".jpg" or ".jpeg" => header.StartsWith(JpegSignature),
            ".png" => header.StartsWith(PngSignature),
            ".webp" => header.Length >= 12 && header.StartsWith(RiffSignature) && header[8..12].SequenceEqual(WebpSignature),
            _ => false
        };
}
