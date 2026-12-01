namespace DayFragrancias.Application.Interfaces;

public interface IImageStorage
{
    /// <summary>Saves the image and returns its app-relative path (e.g. "~/uploads/perfumes/x.jpg").</summary>
    Task<string> SaveAsync(Stream content, string fileExtension, CancellationToken cancellationToken = default);

    Task DeleteAsync(string imagePath, CancellationToken cancellationToken = default);
}
