using System.Threading.RateLimiting;
using DayFragrancias.Application.Interfaces;
using DayFragrancias.Controllers;
using DayFragrancias.Infrastructure.Catalog;
using DayFragrancias.Services;
using Microsoft.AspNetCore.Authentication.Cookies;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddSingleton<IPerfumeCatalog, JsonPerfumeCatalog>();
builder.Services.AddSingleton<ISellerPinValidator, SellerPinValidator>();
builder.Services.AddSingleton<NoteIllustrationProvider>();

// Seller hub: cookie sign-in unlocked by a PIN (Seller:Pin in user-secrets); the tablet stays signed in.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/admin/login";
        options.LogoutPath = "/admin/logout";
        options.Cookie.Name = "DayFragrancias.Seller";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.ExpireTimeSpan = TimeSpan.FromDays(30);
        options.SlidingExpiration = true;
    });

// Slows down PIN guessing: a few attempts per minute for each client address.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(SellerController.LoginRateLimitPolicy, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/store/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

// Customer storefront (cart + WhatsApp) lives under /store; the seller hub (SellerController) lives under /admin.
app.MapControllerRoute(
    name: "store",
    pattern: "store/{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// The site root opens the seller hub.
app.MapGet("/", () => Results.Redirect("/admin"));

app.Run();
