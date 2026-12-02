using DayFragrancias.Application.Dtos;
using DayFragrancias.Application.Interfaces;
using DayFragrancias.Domain.Entities;

namespace DayFragrancias.Services;

public class PerfumeService(IPerfumeRepository perfumeRepository, IImageStorage imageStorage) : IPerfumeService
{
    public Task<bool> AnyAsync(CancellationToken cancellationToken = default) =>
        perfumeRepository.AnyAsync(cancellationToken);

    public Task<IReadOnlyList<Perfume>> GetAllAsync(CancellationToken cancellationToken = default) =>
        perfumeRepository.GetAllAsync(cancellationToken);

    public Task<IReadOnlyList<Perfume>> GetByGenderAsync(PerfumeGender gender, CancellationToken cancellationToken = default) =>
        perfumeRepository.GetByGenderAsync(gender, cancellationToken);

    public Task<Perfume?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        perfumeRepository.GetByIdAsync(id, cancellationToken);

    public async Task<int> CreateAsync(PerfumeInput input, ImageUpload bottleImage, ImageUpload? boxImage, CancellationToken cancellationToken = default)
    {
        await EnsureValidImageAsync(bottleImage, nameof(bottleImage), cancellationToken);
        if (boxImage is not null)
        {
            await EnsureValidImageAsync(boxImage, nameof(boxImage), cancellationToken);
        }

        var perfume = new Perfume { CreatedAt = DateTime.UtcNow };
        ApplyDetails(perfume, input);
        await ApplyNotesAsync(perfume, input, cancellationToken);
        await ApplyOccasionsAsync(perfume, input.Occasions, cancellationToken);

        var savedImages = new List<string>();
        try
        {
            perfume.BottleImagePath = await SaveImageAsync(bottleImage, savedImages, cancellationToken);
            if (boxImage is not null)
            {
                perfume.BoxImagePath = await SaveImageAsync(boxImage, savedImages, cancellationToken);
            }

            await perfumeRepository.AddAsync(perfume, cancellationToken);
            await perfumeRepository.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await DeleteImagesAsync(savedImages, CancellationToken.None);
            throw;
        }

        return perfume.Id;
    }

    public async Task<bool> UpdateAsync(int id, PerfumeInput input, ImageUpload? bottleImage, ImageUpload? boxImage, bool removeBoxImage, CancellationToken cancellationToken = default)
    {
        var perfume = await perfumeRepository.GetByIdAsync(id, cancellationToken);
        if (perfume is null)
        {
            return false;
        }

        if (bottleImage is not null)
        {
            await EnsureValidImageAsync(bottleImage, nameof(bottleImage), cancellationToken);
        }

        if (boxImage is not null)
        {
            await EnsureValidImageAsync(boxImage, nameof(boxImage), cancellationToken);
        }

        ApplyDetails(perfume, input);
        await ApplyNotesAsync(perfume, input, cancellationToken);
        await ApplyOccasionsAsync(perfume, input.Occasions, cancellationToken);

        var savedImages = new List<string>();
        var replacedImages = new List<string>();
        try
        {
            if (bottleImage is not null)
            {
                replacedImages.Add(perfume.BottleImagePath);
                perfume.BottleImagePath = await SaveImageAsync(bottleImage, savedImages, cancellationToken);
            }

            if (boxImage is not null || removeBoxImage)
            {
                if (perfume.BoxImagePath is not null)
                {
                    replacedImages.Add(perfume.BoxImagePath);
                }

                perfume.BoxImagePath = boxImage is not null
                    ? await SaveImageAsync(boxImage, savedImages, cancellationToken)
                    : null;
            }

            await perfumeRepository.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await DeleteImagesAsync(savedImages, CancellationToken.None);
            throw;
        }

        await DeleteImagesAsync(replacedImages, cancellationToken);
        return true;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var perfume = await perfumeRepository.GetByIdAsync(id, cancellationToken);
        if (perfume is null)
        {
            return false;
        }

        var images = new List<string> { perfume.BottleImagePath };
        if (perfume.BoxImagePath is not null)
        {
            images.Add(perfume.BoxImagePath);
        }

        perfumeRepository.Remove(perfume);
        await perfumeRepository.SaveChangesAsync(cancellationToken);
        await DeleteImagesAsync(images, cancellationToken);
        return true;
    }

    private static void ApplyDetails(Perfume perfume, PerfumeInput input)
    {
        perfume.Name = input.Name.Trim();
        perfume.Gender = input.Gender;
        perfume.OlfactoryFamily = input.OlfactoryFamily.Trim();
        perfume.Description = input.Description.Trim();
        perfume.Price = input.Price;
        perfume.Concentration = input.Concentration.Trim();
        perfume.Longevity = input.Longevity.Trim();
        perfume.Projection = input.Projection.Trim();
        perfume.Seasons = JoinDistinct(input.Seasons);
        perfume.TimesOfDay = JoinDistinct(input.TimesOfDay);
    }

    private static string JoinDistinct(IEnumerable<string> values) =>
        string.Join(", ", values
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase));

    private async Task ApplyNotesAsync(Perfume perfume, PerfumeInput input, CancellationToken cancellationToken)
    {
        var requestedLayers = new[]
        {
            (Layer: NoteLayer.Top, Names: NormalizeNames(input.TopNotes)),
            (Layer: NoteLayer.Heart, Names: NormalizeNames(input.HeartNotes)),
            (Layer: NoteLayer.Base, Names: NormalizeNames(input.BaseNotes))
        };

        var allNames = requestedLayers.SelectMany(layer => layer.Names).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var existingNotes = (await perfumeRepository.GetNotesByNamesAsync(allNames, cancellationToken))
            .ToDictionary(note => note.Name, StringComparer.OrdinalIgnoreCase);

        var requested = new List<(Note Note, NoteLayer Layer)>();
        foreach (var (layer, names) in requestedLayers)
        {
            foreach (var name in names)
            {
                if (!existingNotes.TryGetValue(name, out var note))
                {
                    note = new Note { Name = name };
                    existingNotes[name] = note;
                }

                requested.Add((note, layer));
            }
        }

        // Keep matching links to avoid re-inserting the same composite key.
        perfume.Notes.RemoveAll(link => !requested.Any(item => IsSameNote(link, item.Note) && link.Layer == item.Layer));
        foreach (var (note, layer) in requested)
        {
            if (!perfume.Notes.Any(link => IsSameNote(link, note) && link.Layer == layer))
            {
                perfume.Notes.Add(new PerfumeNote { Perfume = perfume, Note = note, Layer = layer });
            }
        }
    }

    private async Task ApplyOccasionsAsync(Perfume perfume, IReadOnlyList<string> occasionNames, CancellationToken cancellationToken)
    {
        var names = NormalizeNames(occasionNames);
        var existingOccasions = (await perfumeRepository.GetOccasionsByNamesAsync(names, cancellationToken))
            .ToDictionary(occasion => occasion.Name, StringComparer.OrdinalIgnoreCase);

        var requested = names
            .Select(name => existingOccasions.TryGetValue(name, out var occasion) ? occasion : new Occasion { Name = name })
            .ToList();

        perfume.Occasions.RemoveAll(link => !requested.Any(occasion => IsSameOccasion(link, occasion)));
        foreach (var occasion in requested)
        {
            if (!perfume.Occasions.Any(link => IsSameOccasion(link, occasion)))
            {
                perfume.Occasions.Add(new PerfumeOccasion { Perfume = perfume, Occasion = occasion });
            }
        }
    }

    private static bool IsSameNote(PerfumeNote link, Note note) =>
        note.Id != 0 ? link.NoteId == note.Id : ReferenceEquals(link.Note, note);

    private static bool IsSameOccasion(PerfumeOccasion link, Occasion occasion) =>
        occasion.Id != 0 ? link.OccasionId == occasion.Id : ReferenceEquals(link.Occasion, occasion);

    private static List<string> NormalizeNames(IEnumerable<string> names) =>
        names
            .Select(name => name.Trim())
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static async Task EnsureValidImageAsync(ImageUpload image, string paramName, CancellationToken cancellationToken)
    {
        var error = await ImageFileValidator.ValidateAsync(image, cancellationToken);
        if (error is not null)
        {
            throw new ArgumentException(error, paramName);
        }
    }

    private async Task<string> SaveImageAsync(ImageUpload image, List<string> savedImages, CancellationToken cancellationToken)
    {
        var path = await imageStorage.SaveAsync(image.Content, ImageFileValidator.GetExtension(image.FileName), cancellationToken);
        savedImages.Add(path);
        return path;
    }

    private async Task DeleteImagesAsync(IEnumerable<string> imagePaths, CancellationToken cancellationToken)
    {
        foreach (var path in imagePaths)
        {
            await imageStorage.DeleteAsync(path, cancellationToken);
        }
    }
}
