using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using DayFragrancias.Application.Interfaces;
using DayFragrancias.Domain.Entities;
using DayFragrancias.Models;

namespace DayFragrancias.Controllers;

public class HomeController(IPerfumeCatalog catalog, IConfiguration configuration) : Controller
{
    private const int FeaturedPerGender = 2;

    public IActionResult Index() => View(BuildFeaturedModel());

    private HomeViewModel BuildFeaturedModel() => new()
    {
        FeaturedMalePerfumes = GetFeatured(PerfumeGender.Male),
        FeaturedFemalePerfumes = GetFeatured(PerfumeGender.Female)
    };

    private List<PerfumeViewModel> GetFeatured(PerfumeGender gender) =>
        catalog.GetByGender(gender)
            .OrderByDescending(perfume => perfume.IsFeatured)
            .ThenByDescending(perfume => perfume.IsAvailable)
            .Take(FeaturedPerGender)
            .ToList();

    public IActionResult Privacy()
    {
        return View();
    }

    public IActionResult Contact()
    {
        var whatsAppDigits = new string((configuration["WhatsApp:PhoneNumber"] ?? string.Empty).Where(char.IsDigit).ToArray());

        var model = new ContactViewModel
        {
            WhatsAppDigits = whatsAppDigits,
            WhatsAppDisplay = FormatPhone(whatsAppDigits),
            InstagramHandle = (configuration["Contact:Instagram"] ?? string.Empty).Trim().TrimStart('@'),
            Email = (configuration["Contact:Email"] ?? string.Empty).Trim()
        };

        return View(model);
    }

    // Formats Brazilian numbers (55 + area code + number); other values are returned as they are.
    private static string FormatPhone(string digits) => digits switch
    {
        { Length: 13 } when digits.StartsWith("55") => $"+55 ({digits[2..4]}) {digits[4..9]}-{digits[9..]}",
        { Length: 12 } when digits.StartsWith("55") => $"+55 ({digits[2..4]}) {digits[4..8]}-{digits[8..]}",
        _ => digits
    };

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
