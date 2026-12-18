using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace ClinicaDental;

public sealed class SupabaseStorageService
{
    public const long MaxFileBytes = 10 * 1024 * 1024;
    public const string PublicBucket = "archivos_publicos";
    public static readonly IReadOnlyDictionary<string, string> AllowedTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png",
        [".webp"] = "image/webp", [".pdf"] = "application/pdf", [".dcm"] = "application/dicom"
    };

    private readonly HttpClient _http;
    private readonly IConfiguration _configuration;
    public SupabaseStorageService(HttpClient http, IConfiguration configuration) { _http = http; _configuration = configuration; }

    public async Task<string> UploadAsync(string objectPath, Stream content, string contentType, CancellationToken ct = default)
    {
        await EnsureBucketAsync(ct);
        var path = ObjectEndpoint(objectPath);
        using var request = CreateRequest(HttpMethod.Post, path);
        request.Headers.Add("x-upsert", "false");
        request.Content = new StreamContent(content);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        using var response = await _http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) throw await ToStorageException(response, ct);
        return objectPath;
    }

    public async Task<string> UploadPublicImageAsync(string objectPath, Stream content, string contentType, CancellationToken ct = default)
    {
        if (contentType is not ("image/jpeg" or "image/png" or "image/webp"))
            throw new InvalidOperationException("El portal solo admite imágenes JPG, PNG o WEBP.");
        await EnsurePublicBucketAsync(ct);
        using var request = CreateRequest(HttpMethod.Post, $"storage/v1/object/{PublicBucket}/{EscapePath(objectPath)}");
        request.Headers.Add("x-upsert", "false");
        request.Content = new StreamContent(content);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        using var response = await _http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) throw await ToStorageException(response, ct);
        var baseUrl = _configuration["Supabase:Url"]!.TrimEnd('/');
        return $"{baseUrl}/storage/v1/object/public/{PublicBucket}/{EscapePath(objectPath)}";
    }

    public async Task DeletePublicImageAsync(string objectPath, CancellationToken ct = default)
    {
        using var request = CreateRequest(HttpMethod.Delete, $"storage/v1/object/{PublicBucket}");
        request.Content = JsonContent.Create(new { prefixes = new[] { objectPath } });
        using var response = await _http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode && response.StatusCode != HttpStatusCode.NotFound)
            throw await ToStorageException(response, ct);
    }

    public async Task<string> CreateSignedUrlAsync(string objectPath, int expiresInSeconds = 300, CancellationToken ct = default)
    {
        using var request = CreateRequest(HttpMethod.Post, $"storage/v1/object/sign/{Bucket}/{EscapePath(objectPath)}");
        request.Content = JsonContent.Create(new { expiresIn = expiresInSeconds });
        using var response = await _http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) throw await ToStorageException(response, ct);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var signed = json.RootElement.TryGetProperty("signedURL", out var signedUrl) ? signedUrl.GetString()
            : json.RootElement.TryGetProperty("signedUrl", out signedUrl) ? signedUrl.GetString() : null;
        if (string.IsNullOrWhiteSpace(signed)) throw new InvalidOperationException("Supabase Storage no devolvió un enlace temporal.");
        var baseUrl = _configuration["Supabase:Url"]!.TrimEnd('/');
        return Uri.TryCreate(signed, UriKind.Absolute, out _) ? signed : $"{baseUrl}/storage/v1{(signed.StartsWith('/') ? signed : $"/{signed}")}";
    }

    public async Task DeleteAsync(string objectPath, CancellationToken ct = default)
    {
        using var request = CreateRequest(HttpMethod.Delete, $"storage/v1/object/{Bucket}");
        request.Content = JsonContent.Create(new { prefixes = new[] { objectPath } });
        using var response = await _http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode && response.StatusCode != HttpStatusCode.NotFound)
            throw await ToStorageException(response, ct);
    }

    private async Task EnsureBucketAsync(CancellationToken ct)
    {
        using var check = CreateRequest(HttpMethod.Get, $"storage/v1/bucket/{Bucket}");
        using var response = await _http.SendAsync(check, ct);
        if (response.IsSuccessStatusCode) return;
        if (response.StatusCode != HttpStatusCode.NotFound) throw await ToStorageException(response, ct);

        using var create = CreateRequest(HttpMethod.Post, "storage/v1/bucket");
        create.Content = JsonContent.Create(new
        {
            id = Bucket,
            name = Bucket,
            @public = false,
            file_size_limit = MaxFileBytes,
            allowed_mime_types = AllowedTypes.Values.Distinct().ToArray()
        });
        using var created = await _http.SendAsync(create, ct);
        if (!created.IsSuccessStatusCode && created.StatusCode != HttpStatusCode.Conflict)
            throw await ToStorageException(created, ct);
    }

    private async Task EnsurePublicBucketAsync(CancellationToken ct)
    {
        using var check = CreateRequest(HttpMethod.Get, $"storage/v1/bucket/{PublicBucket}");
        using var response = await _http.SendAsync(check, ct);
        if (response.IsSuccessStatusCode) return;
        if (response.StatusCode != HttpStatusCode.NotFound) throw await ToStorageException(response, ct);

        using var create = CreateRequest(HttpMethod.Post, "storage/v1/bucket");
        create.Content = JsonContent.Create(new
        {
            id = PublicBucket,
            name = PublicBucket,
            @public = true,
            file_size_limit = 5 * 1024 * 1024,
            allowed_mime_types = new[] { "image/jpeg", "image/png", "image/webp" }
        });
        using var created = await _http.SendAsync(create, ct);
        if (!created.IsSuccessStatusCode && created.StatusCode != HttpStatusCode.Conflict)
            throw await ToStorageException(created, ct);
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string relativePath)
    {
        var baseUrl = _configuration["Supabase:Url"]?.TrimEnd('/');
        var key = _configuration["Supabase:ServiceRoleKey"] ?? _configuration["Supabase:AnonKey"];
        if (string.IsNullOrWhiteSpace(baseUrl) || string.IsNullOrWhiteSpace(key))
            throw new InvalidOperationException("Falta configurar la URL y la clave de servidor para Supabase Storage.");
        var request = new HttpRequestMessage(method, $"{baseUrl}/{relativePath}");
        request.Headers.Add("apikey", key);
        if (!key.StartsWith("sb_secret_", StringComparison.Ordinal)) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        return request;
    }

    private string Bucket => _configuration["Supabase:StorageBucket"] ?? "archivos-clinicos";
    private string ObjectEndpoint(string objectPath) => $"storage/v1/object/{Bucket}/{EscapePath(objectPath)}";
    private static string EscapePath(string path) => string.Join('/', path.Split('/').Select(Uri.EscapeDataString));

    private static async Task<SupabaseStorageException> ToStorageException(HttpResponseMessage response, CancellationToken ct)
    {
        var detail = await response.Content.ReadAsStringAsync(ct);
        var message = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "Supabase Storage rechazó la clave de servidor o sus permisos.",
            HttpStatusCode.RequestEntityTooLarge => "El archivo supera el límite permitido de 10 MB.",
            _ => "No se pudo guardar o recuperar el archivo clínico desde Supabase Storage."
        };
        return new SupabaseStorageException(message, (int)response.StatusCode, detail);
    }
}

public sealed class SupabaseStorageException(string message, int statusCode, string detail) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string Detail { get; } = detail;
}
