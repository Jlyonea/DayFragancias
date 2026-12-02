using System.Collections.Concurrent;
using System.Text;
using DayFragrancias.Models;

namespace DayFragrancias.Services;

/// <summary>
/// Resolves the illustration shown next to each olfactory note: a real photo dropped in
/// wwwroot/images/notes/{slug}.webp|jpg|jpeg|png wins; otherwise a tinted SVG icon from the notes sprite is used.
/// </summary>
public sealed class NoteIllustrationProvider(IWebHostEnvironment environment)
{
    public const string SpritePath = "~/images/notes/notes.svg";
    private const string PhotoFolder = "images/notes";
    private const string FallbackIcon = "note-generic";
    private const string FallbackColor = "#9b7fb6";
    private static readonly string[] PhotoExtensions = [".webp", ".jpg", ".jpeg", ".png"];

    // Ordered: specific names first, so "Pimenta-rosa" is matched before "Rosa" and "Flor de laranjeira" before "Laranja".
    private static readonly (string Keyword, string Icon, string Color)[] Rules =
    [
        ("algodao-doce", "note-sweet", "#ef8fbf"),
        ("flor de laranjeira", "note-flower", "#d9a84e"),
        ("flor de cerejeira", "note-flower", "#ec8fb0"),
        ("flor de tabaco", "note-flower", "#c39a5c"),
        ("folha de tabaco", "note-leaf", "#8f6f34"),
        ("tabaco", "note-leaf", "#8b5e34"),
        ("pimenta-rosa", "note-spice", "#e0728a"),
        ("pimenta rosa", "note-spice", "#e0728a"),
        ("pimenta", "note-spice", "#3f3a36"),
        ("laranja amarga", "note-citrus", "#e2691f"),
        ("laranja", "note-citrus", "#f28c28"),
        ("limao-siciliano", "note-citrus", "#e3be16"),
        ("limao siciliano", "note-citrus", "#e3be16"),
        ("limao", "note-citrus", "#7fbf3a"),
        ("lima", "note-citrus", "#7fbf3a"),
        ("bergamota", "note-citrus", "#9fc23f"),
        ("grapefruit", "note-citrus", "#ef6f62"),
        ("toranja", "note-citrus", "#ef6f62"),
        ("mandarina", "note-citrus", "#f5892a"),
        ("tangerina", "note-citrus", "#f5892a"),
        ("neroli", "note-flower", "#d9b25f"),
        ("uva", "note-grape", "#7b3f9e"),
        ("amora", "note-berry", "#4b2447"),
        ("framboesa", "note-berry", "#d6336c"),
        ("groselha", "note-berry", "#b3243b"),
        ("mirtilo", "note-berry", "#3d4f9e"),
        ("frutas vermelhas", "note-berry", "#c2253f"),
        ("frutas secas", "note-nut", "#9c5530"),
        ("cereja", "note-cherry", "#c8102e"),
        ("morango", "note-strawberry", "#e63946"),
        ("pera", "note-fruit", "#a9be3d"),
        ("maca", "note-fruit", "#d64545"),
        ("pessego", "note-fruit", "#f4a261"),
        ("lichia", "note-fruit", "#e48aa1"),
        ("coco", "note-fruit", "#8b6b4a"),
        ("abacaxi", "note-fruit", "#e9b824"),
        ("manga", "note-fruit", "#f2a33a"),
        ("peonia", "note-rose", "#ef86ad"),
        ("rosa vermelha", "note-rose", "#c1121f"),
        ("rosa", "note-rose", "#d6336c"),
        ("jasmim", "note-flower", "#d8b23c"),
        ("tiare", "note-flower", "#dcb35c"),
        ("ylang", "note-flower", "#e5c23a"),
        ("muguet", "note-flower", "#86b98c"),
        ("geranio", "note-flower", "#e05780"),
        ("violeta", "note-flower", "#7b52ab"),
        ("magnolia", "note-lily", "#dda2b8"),
        ("lirio", "note-lily", "#b9a3dc"),
        ("iris", "note-lily", "#8e7cc3"),
        ("lavanda", "note-lavender", "#8e6cc4"),
        ("alecrim", "note-herb", "#4f8a55"),
        ("salvia", "note-herb", "#75987a"),
        ("hortela", "note-herb", "#2fae6a"),
        ("menta", "note-herb", "#2fae6a"),
        ("manjericao", "note-herb", "#3f9b4f"),
        ("cha", "note-herb", "#6c8f3c"),
        ("musgo", "note-leaf", "#6b8e23"),
        ("patchouli", "note-leaf", "#6b4f2a"),
        ("vetiver", "note-grass", "#7a8b3a"),
        ("oud", "note-wood", "#5c3b1e"),
        ("sandalo", "note-wood", "#c08550"),
        ("cedro", "note-wood", "#a0673a"),
        ("betula", "note-smoke", "#6c6f73"),
        ("madeira", "note-wood", "#8b5a2b"),
        ("cardamomo", "note-spice", "#7aa35a"),
        ("noz-moscada", "note-nut", "#8b5a2b"),
        ("canela", "note-cinnamon", "#a0522d"),
        ("gengibre", "note-root", "#d09a4e"),
        ("acafrao", "note-spice", "#d9480f"),
        ("cravo", "note-spice", "#7a3e1d"),
        ("especiaria", "note-spice", "#b5562b"),
        ("baunilha", "note-pod", "#7a5230"),
        ("fava tonka", "note-pod", "#5b3a29"),
        ("tonka", "note-pod", "#5b3a29"),
        ("cacau", "note-pod", "#6b3e26"),
        ("chocolate", "note-pod", "#5a3522"),
        ("cafe", "note-spice", "#4a2f22"),
        ("amendoa", "note-nut", "#c08552"),
        ("praline", "note-nut", "#a86b3c"),
        ("caramelo", "note-drop", "#c47a2c"),
        ("mel", "note-drop", "#dfa125"),
        ("ambar", "note-resin", "#d98a1c"),
        ("benjoim", "note-resin", "#b8742a"),
        ("labdanum", "note-resin", "#8c4a1c"),
        ("mirra", "note-resin", "#9c5a2a"),
        ("incenso", "note-smoke", "#8a817c"),
        ("almiscar", "note-musk", "#a996c4"),
        ("talco", "note-musk", "#d3a6c0"),
        ("aldeido", "note-sparkle", "#6f9fc8"),
        ("couro", "note-leather", "#6f4429"),
        ("camurca", "note-leather", "#9a6a44"),
        ("marinh", "note-wave", "#2a9dcc"),
        ("oceano", "note-wave", "#2a9dcc"),
        ("aquatic", "note-wave", "#2a9dcc"),
        ("ozon", "note-wave", "#5bb8d9")
    ];

    private readonly ConcurrentDictionary<string, NoteIllustration> _cache = new(StringComparer.OrdinalIgnoreCase);

    // Olfactory family shown under each note; derived from the icon, with overrides where the drawing is shared.
    private static readonly Dictionary<string, string> CategoryByIcon = new(StringComparer.Ordinal)
    {
        ["note-citrus"] = "Cítrico",
        ["note-grape"] = "Frutado",
        ["note-berry"] = "Frutado",
        ["note-cherry"] = "Frutado",
        ["note-strawberry"] = "Frutado",
        ["note-fruit"] = "Frutado",
        ["note-rose"] = "Floral",
        ["note-flower"] = "Floral",
        ["note-lily"] = "Floral",
        ["note-lavender"] = "Aromático",
        ["note-herb"] = "Aromático",
        ["note-leaf"] = "Verde",
        ["note-grass"] = "Terroso",
        ["note-wood"] = "Amadeirado",
        ["note-smoke"] = "Defumado",
        ["note-spice"] = "Especiado",
        ["note-cinnamon"] = "Especiado",
        ["note-root"] = "Especiado",
        ["note-pod"] = "Gourmand",
        ["note-nut"] = "Gourmand",
        ["note-drop"] = "Gourmand",
        ["note-sweet"] = "Gourmand",
        ["note-resin"] = "Ambarado",
        ["note-musk"] = "Almiscarado",
        ["note-sparkle"] = "Aldehídico",
        ["note-leather"] = "Couro",
        ["note-wave"] = "Aquático"
    };

    private static readonly Dictionary<string, string> CategoryByKeyword = new(StringComparer.Ordinal)
    {
        ["noz-moscada"] = "Especiado",
        ["cafe"] = "Gourmand",
        ["coco"] = "Gourmand",
        ["patchouli"] = "Terroso",
        ["musgo"] = "Terroso",
        ["tabaco"] = "Tabaco",
        ["folha de tabaco"] = "Tabaco",
        ["talco"] = "Atalcado",
        ["iris"] = "Atalcado",
        ["frutas secas"] = "Frutado",
        ["betula"] = "Amadeirado",
        ["incenso"] = "Resinoso",
        ["pimenta-rosa"] = "Especiado",
        ["pimenta rosa"] = "Especiado"
    };

    public NoteIllustration Get(string note) => _cache.GetOrAdd(note.Trim(), Resolve);

    private NoteIllustration Resolve(string note)
    {
        var normalized = PerfumeProfile.Normalize(note);
        var rule = Rules.FirstOrDefault(candidate => Matches(normalized, candidate.Keyword));
        var icon = rule.Icon ?? FallbackIcon;
        var color = rule.Color ?? FallbackColor;
        var category = rule.Keyword is not null && CategoryByKeyword.TryGetValue(rule.Keyword, out var overrideCategory)
            ? overrideCategory
            : CategoryByIcon.GetValueOrDefault(icon, string.Empty);

        var slug = ToSlug(normalized);
        return new NoteIllustration(note, slug, icon, color, category, FindPhoto(slug));
    }

    private static bool Matches(string note, string keyword) =>
        note == keyword
        || note.StartsWith(keyword + " ", StringComparison.Ordinal)
        || note.StartsWith(keyword + "-", StringComparison.Ordinal)
        || (keyword.Length > 4 && note.StartsWith(keyword, StringComparison.Ordinal))
        || note.Contains(" " + keyword, StringComparison.Ordinal);

    private string? FindPhoto(string slug)
    {
        foreach (var extension in PhotoExtensions)
        {
            var relativePath = $"{PhotoFolder}/{slug}{extension}";
            if (environment.WebRootFileProvider.GetFileInfo(relativePath).Exists)
            {
                return $"~/{relativePath}";
            }
        }

        return null;
    }

    private static string ToSlug(string normalized)
    {
        var builder = new StringBuilder(normalized.Length);
        foreach (var character in normalized)
        {
            if (char.IsLetterOrDigit(character))
            {
                builder.Append(character);
            }
            else if (builder.Length > 0 && builder[^1] != '-')
            {
                builder.Append('-');
            }
        }

        return builder.ToString().Trim('-');
    }
}

public sealed record NoteIllustration(string Name, string Slug, string Icon, string Color, string Category, string? PhotoPath);
