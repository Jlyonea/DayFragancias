using System.Threading.RateLimiting;
using DayFragrancias.Application.Interfaces;
using DayFragrancias.Controllers;
using DayFragrancias.Infrastructure.Catalog;
using DayFragrancias.Infrastructure.Catalog.Storage;
using DayFragrancias.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddSingleton<IPerfumeCatalog, JsonPerfumeCatalog>();
builder.Services.AddSingleton<ISellerPinValidator, SellerPinValidator>();
builder.Services.AddSingleton<NoteIllustrationProvider>();

// Catalog published from /admin/catalogo (spreadsheet upload + photos), kept in Supabase Storage or in a local folder.
var catalogOptions = builder.Configuration.GetSection(CatalogOptions.SectionName).Get<CatalogOptions>() ?? new CatalogOptions();
if (catalogOptions.Storage.Validate() is { } storageError)
{
    throw new InvalidOperationException($"Configuração do catálogo inválida: {storageError}");
}

builder.Services.Configure<CatalogOptions>(builder.Configuration.GetSection(CatalogOptions.SectionName));
if (catalogOptions.Storage.UsesSupabase)
{
    builder.Services.AddHttpClient(SupabaseCatalogFileStore.HttpClientName, client => SupabaseCatalogFileStore.ConfigureClient(client, catalogOptions.Storage));
    builder.Services.AddSingleton<ICatalogFileStore, SupabaseCatalogFileStore>();
}
else
{
    builder.Services.AddSingleton<ICatalogFileStore>(_ =>
        new LocalCatalogFileStore(catalogOptions.GetLocalStoreDirectory(builder.Environment.ContentRootPath)));
}

builder.Services.AddSingleton<CatalogPhotoLibrary>();
builder.Services.AddSingleton<CatalogImageResolver>();
builder.Services.AddSingleton<CatalogSpreadsheetReader>();
builder.Services.AddSingleton<CatalogPublisher>();
builder.Services.AddHostedService<CatalogStartupSync>();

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

        // Tunnels and proxies (e.g. VS Code port forwarding) rewrite Host to localhost, so absolute redirects would
        // send the browser to localhost on the visitor's device; relative redirects keep it on the public address.
        var redirectToLogin = options.Events.OnRedirectToLogin;
        var redirectToAccessDenied = options.Events.OnRedirectToAccessDenied;
        options.Events.OnRedirectToLogin = context =>
        {
            context.RedirectUri = ToRelativeUri(context.RedirectUri);
            return redirectToLogin(context);
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.RedirectUri = ToRelativeUri(context.RedirectUri);
            return redirectToAccessDenied(context);
        };
    });

// Scheme and client address from a local reverse proxy/tunnel (only loopback proxies are trusted by default).
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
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

app.UseForwardedHeaders();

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

// Photos kept by the local store (created at runtime, so MapStaticAssets cannot serve them). Supabase serves its own photos.
if (!catalogOptions.Storage.UsesSupabase)
{
    var localPhotosDirectory = Path.Combine(catalogOptions.GetLocalStoreDirectory(app.Environment.ContentRootPath), CatalogPhotoLibrary.Folder);
    Directory.CreateDirectory(localPhotosDirectory);
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(localPhotosDirectory),
        RequestPath = CatalogOptions.LocalPhotosRequestPath
    });
}

// Customer storefront (cart + WhatsApp) lives under /store; the seller hub (SellerController) lives under /admin.
app.MapControllerRoute(
    name: "store",
    pattern: "store/{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// The site root opens the seller hub.
app.MapGet("/", () => Results.Redirect("/admin"));

app.Run();

static string ToRelativeUri(string uri) =>
    Uri.TryCreate(uri, UriKind.Absolute, out var absolute) ? absolute.PathAndQuery + absolute.Fragment : uri;
