using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using DayFragrancias.Application.Interfaces;
using DayFragrancias.Domain.Entities;
using DayFragrancias.Models;

namespace DayFragrancias.Controllers;

/// <summary>Seller hub under /admin: catalog lookup for the seller, without cart or checkout.</summary>
[Authorize]
[Route("admin")]
public class SellerController(IPerfumeCatalog catalog, ISellerPinValidator pinValidator) : Controller
{
    public const string LoginRateLimitPolicy = "seller-login";

    private const string MaleTheme = "theme-male";
    private const string FemaleTheme = "theme-female";
    private const int SimilarCount = 4;

    [HttpGet("")]
    public IActionResult Index() => View();

    [HttpGet("male")]
    public IActionResult Male() =>
        View("Catalog", BuildModel(
            PerfumeGender.Male,
            "Masculino",
            "Consulte preços, estoque e notas para indicar a fragrância certa.",
            MaleTheme));

    [HttpGet("female")]
    public IActionResult Female() =>
        View("Catalog", BuildModel(
            PerfumeGender.Female,
            "Feminino",
            "Consulte preços, estoque e notas para indicar a fragrância certa.",
            FemaleTheme));

    [AllowAnonymous]
    [HttpGet("login")]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToLocal(returnUrl);
        }

        return View(new SellerLoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost("login")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(LoginRateLimitPolicy)]
    public async Task<IActionResult> Login(SellerLoginViewModel model)
    {
        if (!pinValidator.IsConfigured)
        {
            model.ErrorMessage = "O PIN do vendedor ainda não foi configurado.";
            model.Pin = null;
            return View(model);
        }

        if (!pinValidator.IsValid(model.Pin))
        {
            model.ErrorMessage = "PIN incorreto. Tente novamente.";
            model.Pin = null;
            return View(model);
        }

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, "Seller"), new Claim(ClaimTypes.Role, "Seller")],
            CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = true });

        return RedirectToLocal(model.ReturnUrl);
    }

    [HttpPost("logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    private IActionResult RedirectToLocal(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(Index));

    private CatalogViewModel BuildModel(PerfumeGender gender, string title, string subtitle, string theme)
    {
        var perfumes = catalog.GetByGender(gender);
        var queuePerfumes = catalog.GetAll();

        return new CatalogViewModel
        {
            Title = title,
            Subtitle = subtitle,
            Theme = theme,
            Perfumes = perfumes,
            QueuePerfumes = queuePerfumes,
            Brands = GetDistinctSorted(perfumes.Select(perfume => perfume.Brand)),
            Families = GetDistinctSorted(perfumes.SelectMany(perfume => perfume.OlfactoryFamily.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))),
            Occasions = GetDistinctSorted(perfumes.SelectMany(perfume => perfume.Occasions)),
            SimilarPerfumes = queuePerfumes.ToDictionary(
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
