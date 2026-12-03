using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace DayFragrancias.Infrastructure.Catalog.Storage;

/// <summary>
/// Supabase Storage through its REST API (/storage/v1), authenticated with the project secret key. The bucket must be public so the
/// browser can load the photos straight from the Supabase CDN.
/// </summary>
public sealed class SupabaseCatalogFileStore : ICatalogFileStore
{
    public const string HttpClientName = "supabase-storage";

    private const int PhotoCacheSeconds = 3600;
    private const int ListPageSize = 1000;
    private const int MaxErrorLength = 300;
    private const string FolderPlaceholder = ".emptyFolderPlaceholder";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly string _bucket;
    private readonly string _publicBaseUrl;

    public SupabaseCatalogFileStore(IHttpClientFactory httpClientFactory, IOptions<CatalogOptions> options)
    {
        var storage = options.Value.Storage;
        _httpClientFactory = httpClientFactory;
        _bucket = Uri.EscapeDataString(storage.SupabaseBucket.Trim());
        _publicBaseUrl = $"{storage.SupabaseUrl!.Trim().TrimEnd('/')}/storage/v1/object/public/{_bucket}/";
    }

    public string DisplayName => "Supabase Storage";

    /// <summary>Configures the named client: base address and the secret key in "apikey" and "Authorization", as supabase-js does.</summary>
    public static void ConfigureClient(HttpClient client, CatalogStorageOptions storage)
    {
        client.BaseAddress = new Uri($"{storage.SupabaseUrl!.Trim().TrimEnd('/')}/storage/v1/");
        client.Timeout = TimeSpan.FromSeconds(60);
        var key = storage.SupabaseSecretKey!.Trim();
        client.DefaultRequestHeaders.Add("apikey", key);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
    }

    public async Task<byte[]?> ReadAsync(string path, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"object/authenticated/{_bucket}/{EncodePath(path)}");
        request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
        using var response = await SendAsync(request, $"ler {path}", cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            return await response.Content.ReadAsByteArrayAsync(cancellationToken);
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (IsNotFound(response.StatusCode, body))
        {
            return null;
        }

        throw Failure($"ler {path}", response.StatusCode, body);
    }

    public async Task WriteAsync(string path, byte[] content, string contentType, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"object/{_bucket}/{EncodePath(path)}")
        {
            Content = new ByteArrayContent(content)
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        request.Headers.Add("x-upsert", "true");

        // Photo URLs carry ?v=<update time>, so they can be cached; the catalog files are always read fresh.
        var cacheSeconds = path.StartsWith(CatalogPhotoLibrary.Folder + "/", StringComparison.Ordinal) ? PhotoCacheSeconds : 0;
        request.Headers.CacheControl = new CacheControlHeaderValue { MaxAge = TimeSpan.FromSeconds(cacheSeconds) };

        using var response = await SendAsync(request, $"gravar {path}", cancellationToken);
        await EnsureSuccessAsync(response, $"gravar {path}", cancellationToken);
    }

    public async Task DeleteAsync(string path, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"object/{_bucket}")
        {
            Content = JsonContent.Create(new { prefixes = new[] { path } })
        };
        using var response = await SendAsync(request, $"excluir {path}", cancellationToken);
        await EnsureSuccessAsync(response, $"excluir {path}", cancellationToken);
    }

    public async Task<IReadOnlyList<StoredFile>> ListAsync(string folder, CancellationToken cancellationToken)
    {
        var files = new List<StoredFile>();
        for (var offset = 0; ; offset += ListPageSize)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"object/list/{_bucket}")
            {
                Content = JsonContent.Create(new
                {
                    prefix = folder,
                    limit = ListPageSize,
                    offset,
                    sortBy = new { column = "name", order = "asc" }
                })
            };
            using var response = await SendAsync(request, $"listar {folder}", cancellationToken);
            await EnsureSuccessAsync(response, $"listar {folder}", cancellationToken);

            using var document = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(cancellationToken));
            var count = 0;
            foreach (var item in document.RootElement.EnumerateArray())
            {
                count++;
                var name = item.TryGetProperty("name", out var nameElement) ? nameElement.GetString() : null;

                // Sub-folders come back with a null id.
                if (string.IsNullOrEmpty(name) || name == FolderPlaceholder
                    || !item.TryGetProperty("id", out var id) || id.ValueKind == JsonValueKind.Null)
                {
                    continue;
                }

                var size = item.TryGetProperty("metadata", out var metadata) && metadata.ValueKind == JsonValueKind.Object
                    && metadata.TryGetProperty("size", out var sizeElement) && sizeElement.TryGetInt64(out var bytes)
                    ? bytes
                    : 0;
                var updatedAt = item.TryGetProperty("updated_at", out var updated) && updated.ValueKind == JsonValueKind.String
                    && DateTimeOffset.TryParse(updated.GetString(), out var timestamp)
                    ? timestamp
                    : DateTimeOffset.UnixEpoch;
                files.Add(new StoredFile(name, size, updatedAt));
            }

            if (count < ListPageSize)
            {
                return files;
            }
        }
    }

    public string GetPublicUrl(string path) => _publicBaseUrl + EncodePath(path);

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, string action, CancellationToken cancellationToken)
    {
        try
        {
            return await _httpClientFactory.CreateClient(HttpClientName).SendAsync(request, cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new CatalogStoreException($"Sem conexão com o Supabase Storage ao {action}: {exception.Message}", exception);
        }
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, string action, CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw Failure(action, response.StatusCode, await response.Content.ReadAsStringAsync(cancellationToken));
        }
    }

    /// <summary>
    /// Storage answers a missing object with HTTP 400 and {"statusCode":"404","error":"not_found"} (older versions use HTTP 404).
    /// A missing bucket also says 404, but it is a configuration error and must not look like an empty catalog.
    /// </summary>
    private static bool IsNotFound(HttpStatusCode status, string body) =>
        !body.Contains("Bucket not found", StringComparison.OrdinalIgnoreCase)
        && (status == HttpStatusCode.NotFound
            || (status == HttpStatusCode.BadRequest && (body.Contains("not_found", StringComparison.OrdinalIgnoreCase) || body.Contains("\"404\"", StringComparison.Ordinal))));

    private static CatalogStoreException Failure(string action, HttpStatusCode status, string body)
    {
        var hint = status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
            || body.Contains("Unauthorized", StringComparison.OrdinalIgnoreCase) || body.Contains("signature", StringComparison.OrdinalIgnoreCase)
            ? " Confira a chave secreta (Catalog:Storage:SupabaseSecretKey)."
            : body.Contains("Bucket not found", StringComparison.OrdinalIgnoreCase)
                ? " Confira o nome do bucket (Catalog:Storage:SupabaseBucket)."
                : string.Empty;
        var detail = body.Length > MaxErrorLength ? body[..MaxErrorLength] + "…" : body;
        return new CatalogStoreException($"O Supabase Storage recusou {action} (HTTP {(int)status}).{hint} Detalhe: {detail}");
    }

    private static string EncodePath(string path) => string.Join('/', path.Split('/').Select(Uri.EscapeDataString));
}
