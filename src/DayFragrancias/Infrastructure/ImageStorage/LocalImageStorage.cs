using DayFragrancias.Application.Interfaces;

namespace DayFragrancias.Infrastructure.ImageStorage;

public class LocalImageStorage(IWebHostEnvironment environment) : IImageStorage
{
    private const string UploadFolder = "uploads/perfumes";

    public async Task<string> SaveAsync(Stream content, string fileExtension, CancellationToken cancellationToken = default)
    {
        var directory = Path.Combine(environment.WebRootPath, UploadFolder);
        Directory.CreateDirectory(directory);

        var fileName = $"{Guid.NewGuid():N}{fileExtension.ToLowerInvariant()}";
        var fullPath = Path.Combine(directory, fileName);

        await using var fileStream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write);
        await content.CopyToAsync(fileStream, cancellationToken);

        return $"~/{UploadFolder}/{fileName}";
    }

    public Task DeleteAsync(string imagePath, CancellationToken cancellationToken = default)
    {
        var uploadPrefix = $"~/{UploadFolder}/";
        if (string.IsNullOrWhiteSpace(imagePath) || !imagePath.StartsWith(uploadPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return Task.CompletedTask;
        }

        var fileName = Path.GetFileName(imagePath);
        var fullPath = Path.Combine(environment.WebRootPath, UploadFolder, fileName);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }
}
