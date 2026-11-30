using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using DayFragancias.Models;

namespace DayFragancias.Controllers;

public class HomeController : Controller
{
    private const int FeaturedPerGender = 2;

    public IActionResult Index()
    {
        var model = new HomeViewModel
        {
            FeaturedMalePerfumes = CatalogController.GetMaleMockPerfumes().Take(FeaturedPerGender).ToList(),
            FeaturedFemalePerfumes = CatalogController.GetFemaleMockPerfumes().Take(FeaturedPerGender).ToList()
        };

        return View(model);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    public IActionResult Contact()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
