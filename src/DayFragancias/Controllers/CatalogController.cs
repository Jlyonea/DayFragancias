using Microsoft.AspNetCore.Mvc;
using DayFragancias.Application.Interfaces;
using DayFragancias.Domain.Entities;
using DayFragancias.Models;

namespace DayFragancias.Controllers;

public class CatalogController(IPerfumeCatalog catalog) : Controller
{
    private const string MaleTheme = "theme-male";
    private const string FemaleTheme = "theme-female";
    private const int SimilarCount = 4;

    public IActionResult Male() =>
        View("Index", BuildModel(
            PerfumeGender.Male,
            "Masculino",
            "Fragrâncias intensas, marcantes e sofisticadas.",
            MaleTheme));

    public IActionResult Female() =>
        View("Index", BuildModel(
            PerfumeGender.Female,
            "Feminino",
            "Fragrâncias vibrantes, delicadas e cheias de personalidade.",
            FemaleTheme));

    private CatalogViewModel BuildModel(PerfumeGender gender, string title, string subtitle, string theme)
    {
        var perfumes = catalog.GetByGender(gender);

        return new CatalogViewModel
        {
            Title = title,
            Subtitle = subtitle,
            Theme = theme,
            Perfumes = perfumes,
            Brands = GetDistinctSorted(perfumes.Select(perfume => perfume.Brand)),
            Families = GetDistinctSorted(perfumes.SelectMany(perfume => perfume.OlfactoryFamily.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))),
            SimilarPerfumes = perfumes.ToDictionary(
                perfume => perfume.Id,
                perfume => catalog.GetSimilar(perfume, SimilarCount))
        };
    }

    private static List<string> GetDistinctSorted(IEnumerable<string> values) =>
        values
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.CurrentCulture)
            .ToList();
}
