using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace ClinicaDental;

public sealed class SupabaseAuthService
{
    private readonly HttpClient _http;
    private readonly IConfiguration _configuration;

    public SupabaseAuthService(HttpClient http, IConfiguration configuration)
    {
        _http = http;
        _configuration = configuration;
    }

    public async Task<AuthResult> SignUpAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var json = await SendAsync("auth/v1/signup", new { email, password }, cancellationToken);
        return ParseUser(json, signup: true);
    }

    public async Task<AuthResult> SignInAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var json = await SendAsync("auth/v1/token?grant_type=password", new { email, password }, cancellationToken);
        return ParseUser(json, signup: false);
    }

    public async Task<AuthResult> VerifyOtpAsync(string email, string token, string type, CancellationToken cancellationToken = default)
    {
        var json = await SendAsync("auth/v1/verify", new { email, token, type }, cancellationToken);
        return ParseUser(json, signup: false);
    }

    public Task ResendSignupOtpAsync(string email, CancellationToken cancellationToken = default) =>
        SendWithoutResultAsync("auth/v1/resend", new { email, type = "signup" }, cancellationToken);

    public Task RequestPasswordResetAsync(string email, CancellationToken cancellationToken = default) =>
        SendWithoutResultAsync("auth/v1/recover", new { email }, cancellationToken);

    public async Task UpdatePasswordAsync(string accessToken, string newPassword, CancellationToken cancellationToken = default)
    {
        using var json = await SendAsync("auth/v1/user", new { password = newPassword }, HttpMethod.Put, accessToken, cancellationToken);
    }

    public async Task DeleteUserAsync(Guid authId, CancellationToken cancellationToken = default)
    {
        var baseUrl = _configuration["Supabase:Url"]?.TrimEnd('/');
        var serviceKey = _configuration["Supabase:ServiceRoleKey"];
        if (string.IsNullOrWhiteSpace(baseUrl) || string.IsNullOrWhiteSpace(serviceKey))
            throw new InvalidOperationException("Para eliminar cuentas de Auth configura Supabase:ServiceRoleKey como secreto de servidor.");

        using var request = new HttpRequestMessage(HttpMethod.Delete, $"{baseUrl}/auth/v1/admin/users/{authId:D}");
        request.Headers.Add("apikey", serviceKey);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", serviceKey);
        using var response = await _http.SendAsync(request, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return;
        if (!response.IsSuccessStatusCode)
        {
            throw new SupabaseAuthException("Supabase no pudo eliminar la cuenta de acceso. El perfil local se conservó.", (int)response.StatusCode);
        }
    }

    private async Task<JsonDocument> SendAsync(string path, object payload, CancellationToken cancellationToken) =>
        await SendAsync(path, payload, HttpMethod.Post, null, cancellationToken);

    private async Task<JsonDocument> SendAsync(string path, object payload, HttpMethod method, string? bearerToken, CancellationToken cancellationToken)
    {
        var apiKey = _configuration["Supabase:ServiceRoleKey"] ?? _configuration["Supabase:AnonKey"];
        if (_http.BaseAddress == null)
            throw new InvalidOperationException("El cliente HTTP de Supabase no tiene BaseAddress. Configura SUPABASE_URL y registra SupabaseAuthService mediante AddHttpClient.");
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("Falta configurar SUPABASE_ANON_KEY o SUPABASE_SERVICE_ROLE_KEY para autenticación.");

        using var request = new HttpRequestMessage(method, path);
        request.Headers.Add("apikey", apiKey);
        if (!string.IsNullOrWhiteSpace(bearerToken)) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        using var response = await _http.SendAsync(request, cancellationToken);
        var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var safeMessage = "No se pudo completar la autenticación. Revisa el correo, el código y la configuración de Supabase Auth.";
            try
            {
                using var error = JsonDocument.Parse(responseText);
                var message = error.RootElement.TryGetProperty("msg", out var msg) ? msg.GetString()
                    : error.RootElement.TryGetProperty("message", out var detail) ? detail.GetString()
                    : error.RootElement.TryGetProperty("error_description", out var description) ? description.GetString() : null;
                if (!string.IsNullOrWhiteSpace(message)) safeMessage = message;
            }
            catch (JsonException) { }
            throw new SupabaseAuthException(safeMessage, (int)response.StatusCode);
        }
        return JsonDocument.Parse(string.IsNullOrWhiteSpace(responseText) ? "{}" : responseText);
    }

    private async Task SendWithoutResultAsync(string path, object payload, CancellationToken cancellationToken)
    {
        using var result = await SendAsync(path, payload, cancellationToken);
    }

    private static AuthResult ParseUser(JsonDocument json, bool signup)
    {
        using (json)
        {
            var root = json.RootElement;
            // GoTrue returns a UserSchema directly while email confirmation is pending,
            // and an AccessTokenResponse containing "user" when it creates a session.
            var user = root.TryGetProperty("user", out var nestedUser) ? nestedUser : root;
            if (!user.TryGetProperty("id", out var id) || !Guid.TryParse(id.GetString(), out var authId))
                throw new InvalidOperationException("Supabase no devolvió un usuario válido.");
            if (signup && user.TryGetProperty("identities", out var identities) &&
                identities.ValueKind == JsonValueKind.Array && identities.GetArrayLength() == 0)
                throw new SupabaseAuthException("Este correo ya tiene una cuenta confirmada. Inicia sesión con ese correo.", 409);
            var email = user.TryGetProperty("email", out var emailElement) ? emailElement.GetString() ?? string.Empty : string.Empty;
            var hasSession = root.TryGetProperty("access_token", out var accessToken) && !string.IsNullOrWhiteSpace(accessToken.GetString());
            var token = hasSession ? accessToken.GetString() : null;
            return new AuthResult(authId, email, hasSession, token);
        }
    }
}

public sealed record AuthResult(Guid AuthId, string Email, bool HasSession, string? AccessToken);
public sealed class SupabaseAuthException(string message, int statusCode) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
