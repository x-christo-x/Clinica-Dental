using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using ClinicaDental;
using ClinicaDental.Models;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

// Render variables are plain environment variables, not shell substitutions inside appsettings.json.
// Resolve both common naming styles and reject unresolved ${...} placeholders at startup.
var supabaseUrl = Environment.GetEnvironmentVariable("SUPABASE_URL")
    ?? builder.Configuration["Supabase:Url"];
var supabaseAnonKey = Environment.GetEnvironmentVariable("SUPABASE_ANON_KEY")
    ?? builder.Configuration["Supabase:AnonKey"];
var supabaseServiceRoleKey = Environment.GetEnvironmentVariable("SUPABASE_SERVICE_ROLE_KEY")
    ?? builder.Configuration["Supabase:ServiceRoleKey"];
if (string.IsNullOrWhiteSpace(supabaseUrl) || supabaseUrl.Contains("${", StringComparison.Ordinal) ||
    !Uri.TryCreate(supabaseUrl, UriKind.Absolute, out var supabaseUri) || supabaseUri.Scheme != Uri.UriSchemeHttps)
    throw new InvalidOperationException("Configura SUPABASE_URL en Render con la URL HTTPS del proyecto (https://<project-ref>.supabase.co).");
if (string.IsNullOrWhiteSpace(supabaseAnonKey) || supabaseAnonKey.Contains("${", StringComparison.Ordinal))
    throw new InvalidOperationException("Configura SUPABASE_ANON_KEY en Render con la clave anon/public del proyecto.");
if (string.IsNullOrWhiteSpace(supabaseServiceRoleKey) || supabaseServiceRoleKey.Contains("${", StringComparison.Ordinal))
    throw new InvalidOperationException("Configura SUPABASE_SERVICE_ROLE_KEY en Render con la clave secreta del servidor.");
builder.Configuration["Supabase:Url"] = supabaseUri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
builder.Configuration["Supabase:AnonKey"] = supabaseAnonKey;
builder.Configuration["Supabase:ServiceRoleKey"] = supabaseServiceRoleKey;

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddMemoryCache();
builder.Services.AddResponseCompression(options => options.EnableForHttps = true);
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // Render terminates TLS at its proxy, whose addresses can change between deployments.
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});
var dataProtectionPath = Environment.GetEnvironmentVariable("DATA_PROTECTION_KEYS_PATH");
if (!string.IsNullOrWhiteSpace(dataProtectionPath))
{
    Directory.CreateDirectory(dataProtectionPath);
    builder.Services.AddDataProtection()
        .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionPath))
        .SetApplicationName("MasSonrisa.ClinicaDental");
}
builder.Services.AddHttpClient<SupabaseAuthService>((_, client) =>
{
    // Set one validated origin for every Auth request; request paths stay relative.
    client.BaseAddress = new Uri(builder.Configuration["Supabase:Url"]!.TrimEnd('/') + "/", UriKind.Absolute);
});
builder.Services.AddHttpClient<SupabaseStorageService>();
builder.Services.AddScoped<PatientFilesService>();
builder.Services.AddScoped<ClinicaDental.Services.AppointmentEligibility>();
builder.Services.AddScoped<ClinicaDental.Services.AppointmentNotificationQueue>();
builder.Services.AddHttpClient();
builder.Services.AddHostedService<ClinicaDental.Services.AppointmentNotificationWorker>();
builder.Services.AddAntiforgery(options =>
{
    // Use a new, stable cookie name so browsers discard tokens issued by the
    // earlier ephemeral Render deployment/key ring.
    options.Cookie.Name = "__Host-MasSonrisa-Antiforgery-v2";
    options.Cookie.Path = "/";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
        await context.HttpContext.Response.WriteAsync("Demasiadas solicitudes en poco tiempo. Espera un minuto e inténtalo de nuevo.", cancellationToken);
    };
    options.AddPolicy("public-auth", context => RateLimitPartition.GetFixedWindowLimiter(
        $"{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}:{(HttpMethods.IsGet(context.Request.Method) ? "get" : "write")}",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = context.Request.Method == HttpMethods.Get ? 60 : 12,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
});

// Configurar DbContext con PostgreSQL en Supabase
var configuredConnectionString = builder.Configuration.GetConnectionString("ClinicaDbConnection")
    ?? throw new InvalidOperationException("Connection string 'ClinicaDbConnection' no encontrada.");
var connectionString = NormalizeSupabaseConnectionString(configuredConnectionString);

builder.Services.AddDbContext<ClinicaDbContext>(options =>
{
    options.UseNpgsql(connectionString,
        npgsqlOptions =>
        {
            // Keep a transient hosted-database stall from freezing the first
            // post-login dashboard for the default 30-second command timeout.
            npgsqlOptions.CommandTimeout(15);
            npgsqlOptions.EnableRetryOnFailure(
                maxRetryCount: 1,
                maxRetryDelay: TimeSpan.FromSeconds(2),
                errorCodesToAdd: null);
        });
});

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    });
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .RequireRole("Secretaria", "Odontologo", "Administrador")
        .Build();
});

var app = builder.Build();

// El esquema se administra en Supabase. La aplicación solo consulta y modifica
// las tablas existentes; no aplica migraciones al iniciar.

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseForwardedHeaders();
app.UseHttpsRedirection();
app.UseResponseCompression();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = context =>
    {
        // Versioned assets can be cached longer than unversioned files.
        var versioned = context.Context.Request.Query.ContainsKey("v");
        context.Context.Response.Headers.CacheControl = versioned
            ? "public,max-age=31536000,immutable" : "public,max-age=86400";
    }
});

app.UseRouting();

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

static string NormalizeSupabaseConnectionString(string configuredValue)
{
    if (!Uri.TryCreate(configuredValue, UriKind.Absolute, out var uri) ||
        (uri.Scheme != "postgresql" && uri.Scheme != "postgres"))
    {
        return configuredValue;
    }

    var userInfo = Uri.UnescapeDataString(uri.UserInfo);
    var separator = userInfo.IndexOf(':');
    if (separator <= 0 || separator == userInfo.Length - 1)
        throw new InvalidOperationException("La URL de Supabase debe incluir usuario y contraseña.");

    var database = Uri.UnescapeDataString(uri.AbsolutePath.Trim('/'));
    if (string.IsNullOrWhiteSpace(uri.Host) || string.IsNullOrWhiteSpace(database))
        throw new InvalidOperationException("La URL de Supabase debe incluir servidor y base de datos.");

    return new NpgsqlConnectionStringBuilder
    {
        Host = uri.Host,
        Port = uri.IsDefaultPort ? 5432 : uri.Port,
        Database = database,
        Username = userInfo[..separator],
        Password = userInfo[(separator + 1)..],
        SslMode = SslMode.Require,
        KeepAlive = 30,
        ConnectionLifetime = 240,
        MaxPoolSize = 20
    }.ConnectionString;
}
