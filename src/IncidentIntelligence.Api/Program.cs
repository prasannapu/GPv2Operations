using IncidentIntelligence.Application;
using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Api.Services;
using IncidentIntelligence.Infrastructure;
using IncidentIntelligence.Api.Authentication;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsDevelopment())
{
    var keyStorePath = Path.Combine(builder.Environment.ContentRootPath, ".local-data-protection-keys");
    Directory.CreateDirectory(keyStorePath);
    var dataProtection = builder.Services.AddDataProtection()
        .PersistKeysToFileSystem(new DirectoryInfo(keyStorePath))
        .SetApplicationName("GPv2IncidentIntelligence");
    if (OperatingSystem.IsWindows())
        dataProtection.ProtectKeysWithDpapi();
}

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var configuredAuthenticationMode = builder.Configuration["Authentication:Mode"];
var authenticationMode = string.IsNullOrWhiteSpace(configuredAuthenticationMode)
    ? AuthenticationMode.Local
    : configuredAuthenticationMode.Trim().ToUpperInvariant() switch
    {
        "LOCAL" => AuthenticationMode.Local,
        "SUPABASE" => AuthenticationMode.Supabase,
        _ => throw new InvalidOperationException(
            "Authentication:Mode must be either 'Local' or 'Supabase'.")
    };

builder.Services.AddSingleton(new AuthenticationModeOptions(authenticationMode));

if (authenticationMode == AuthenticationMode.Local)
{
    var username = builder.Configuration["Authentication:Username"]?.Trim();
    var password = builder.Configuration["Authentication:Password"];
    if (string.IsNullOrWhiteSpace(username)
        || string.IsNullOrWhiteSpace(password)
        || password.Length < 12)
    {
        throw new InvalidOperationException(
            "Configure Authentication:Username and Authentication:Password (at least 12 characters) when Authentication:Mode is Local.");
    }

    builder.Services.AddSingleton<ILocalAuthenticationService>(
        new LocalAuthenticationService(username, password));
}

if (authenticationMode == AuthenticationMode.Supabase)
{
    var supabaseUrl = builder.Configuration["Supabase:Url"];
    var supabasePublishableKey = builder.Configuration["Supabase:PublishableKey"];
    if (string.IsNullOrWhiteSpace(supabasePublishableKey))
    {
        throw new InvalidOperationException(
            "Configure Supabase:Url and Supabase:PublishableKey when Authentication:Mode is Supabase.");
    }

    SupabaseAccessTokenValidator.CreateUserEndpoint(supabaseUrl);
}

builder.Services.AddHttpClient<ISupabaseAccessTokenValidator, SupabaseAccessTokenValidator>(
    client => client.Timeout = TimeSpan.FromSeconds(10));
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "IncidentIntelligence.Antiforgery";
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
});
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "IncidentIntelligence.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = builder.Environment.IsDevelopment()
            ? SameSiteMode.Lax
            : SameSiteMode.None;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

const string CorsPolicy = "frontend";
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
                    ?? ["http://localhost:5199"];
builder.Services.AddCors(options => options.AddPolicy(CorsPolicy, policy => policy
    .WithOrigins(allowedOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 128 * 1024 * 1024;
});

var databaseProvider = builder.Configuration["Database:Provider"] ?? "Sqlite";
var configuredCsvSeed = builder.Configuration.GetValue<bool?>("Data:EnableCsvSeed");
var enableCsvSeed = configuredCsvSeed
                    ?? !string.Equals(databaseProvider, "Postgres", StringComparison.OrdinalIgnoreCase);

// The demo auto-loads the bundled ServiceNow export so real data is present on first run.
// Prefer an explicit Data:SeedFilePath, otherwise look for the export in the well-known
// locations used by local development (../../data) and published deployments (data).
var configuredSeedPath = builder.Configuration["Data:SeedFilePath"];
var seedPath = !string.IsNullOrWhiteSpace(configuredSeedPath)
    ? Path.GetFullPath(configuredSeedPath)
    : ResolveDefaultSeedPath(builder.Environment.ContentRootPath);

// PostgreSQL deployments must use the PostgreSQL KB source; never fall back to bundled JSON.
var configuredPlaybookSource = builder.Configuration["Data:PlaybookSource"];
var isPostgresProvider = string.Equals(databaseProvider, "Postgres", StringComparison.OrdinalIgnoreCase);
if (isPostgresProvider
    && !string.IsNullOrWhiteSpace(configuredPlaybookSource)
    && !string.Equals(configuredPlaybookSource, "Postgres", StringComparison.OrdinalIgnoreCase))
{
    throw new InvalidOperationException(
        "PostgreSQL mode requires Data:PlaybookSource=Postgres; JSON playbook fallback is disabled.");
}

var playbookSource = isPostgresProvider
    ? "Postgres"
    : configuredPlaybookSource ?? "Json";
var configuredPlaybookPath = builder.Configuration["Data:PlaybookSourceFilePath"];
var playbookPath = !string.IsNullOrWhiteSpace(configuredPlaybookPath)
    ? Path.GetFullPath(configuredPlaybookPath)
    : ResolveDefaultPlaybookSourcePath(builder.Environment.ContentRootPath);

builder.Services.AddApplication(
    options =>
    {
        options.SeedFilePath = seedPath;
        options.EnableCsvSeed = enableCsvSeed;
    },
    options =>
    {
        options.Source = playbookSource;
        options.FilePath = playbookPath;
    });

static string ResolveDefaultSeedPath(string contentRoot)
    => ResolveDefaultDataFile(contentRoot, "tasks.csv");

static string ResolveDefaultPlaybookSourcePath(string contentRoot)
    => ResolveDefaultDataFile(contentRoot, Path.Combine("knowledge", "kb_articles.json"));

static string ResolveDefaultDataFile(string contentRoot, string relativePath)
{
    var candidates = new[]
    {
        Path.Combine(contentRoot, "data", relativePath),
        Path.Combine(contentRoot, "..", "..", "data", relativePath),
        Path.Combine(contentRoot, "..", "data", relativePath),
    };
    foreach (var candidate in candidates)
    {
        var full = Path.GetFullPath(candidate);
        if (File.Exists(full)) return full;
    }
    return Path.GetFullPath(candidates[0]);
}

string connectionString;

switch (databaseProvider)
{
    case "Sqlite":
        var explicitConnectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Default");
        var isLinuxAppService = OperatingSystem.IsLinux()
                                && !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WEBSITE_INSTANCE_ID"));
        connectionString = !string.IsNullOrWhiteSpace(explicitConnectionString)
            ? explicitConnectionString
            : isLinuxAppService
                ? "Data Source=/tmp/gpv2-incidents.db"
                : builder.Configuration.GetConnectionString("Default") ?? "Data Source=gpv2-incidents.db";
        EnsureSqliteDirectory(connectionString);
        break;

    case "Postgres":
        connectionString = builder.Configuration.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException(
                "Database:Provider is 'Postgres', but ConnectionStrings:Postgres is not configured.");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "Database:Provider is 'Postgres', but ConnectionStrings:Postgres is not configured.");
        break;

    default:
        throw new InvalidOperationException($"Unsupported database provider: {databaseProvider}");
}

builder.Services.AddInfrastructure(databaseProvider, connectionString);

var copilotProvider = builder.Configuration["Copilot:Provider"]?.Trim() ?? "Ollama";
switch (copilotProvider.ToUpperInvariant())
{
    case "OLLAMA":
    {
        var ollamaBaseUrl = builder.Configuration["Copilot:Ollama:BaseUrl"] ?? "http://localhost:11434/";
        if (!Uri.TryCreate(ollamaBaseUrl, UriKind.Absolute, out var ollamaBaseUri)
            || ollamaBaseUri.Scheme is not ("http" or "https"))
        {
            throw new InvalidOperationException("Copilot:Ollama:BaseUrl must be an absolute HTTP or HTTPS URL.");
        }

        builder.Services.AddHttpClient<ICopilotChatService, OllamaCopilotChatService>(client =>
        {
            client.BaseAddress = new Uri(ollamaBaseUri.AbsoluteUri.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromMinutes(3);
        });
        break;
    }
    case "GROQ":
    {
        var groqApiKey = builder.Configuration["Copilot:Groq:ApiKey"];
        if (string.IsNullOrWhiteSpace(groqApiKey))
            throw new InvalidOperationException("Copilot:Groq:ApiKey must be configured when Copilot:Provider is Groq.");

        var groqBaseUrl = builder.Configuration["Copilot:Groq:BaseUrl"] ?? "https://api.groq.com/openai/v1/";
        if (!Uri.TryCreate(groqBaseUrl, UriKind.Absolute, out var groqBaseUri)
            || groqBaseUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException("Copilot:Groq:BaseUrl must be an absolute HTTPS URL.");
        }

        builder.Services.AddHttpClient<ICopilotChatService, GroqCopilotChatService>(client =>
        {
            client.BaseAddress = new Uri(groqBaseUri.AbsoluteUri.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromMinutes(3);
        });
        break;
    }
    default:
        throw new InvalidOperationException(
            $"Unsupported Copilot:Provider '{copilotProvider}'. Supported providers are Ollama and Groq.");
}

// SQLite does not create missing folders. Create the configured parent directory
// before Entity Framework opens the database.
static void EnsureSqliteDirectory(string connectionString)
{
    const string key = "Data Source=";
    var index = connectionString.IndexOf(key, StringComparison.OrdinalIgnoreCase);
    if (index < 0) return;
    var path = connectionString[(index + key.Length)..].Split(';')[0].Trim();
    if (string.IsNullOrWhiteSpace(path) || path == ":memory:") return;
    var directory = Path.GetDirectoryName(Path.GetFullPath(path));
    if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
}

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var initializer = scope.ServiceProvider.GetRequiredService<IncidentDbInitializer>();
    await initializer.InitializeAsync();

    var playbookInitializer =
        scope.ServiceProvider.GetRequiredService<IInvestigationPlaybookSourceInitializer>();
    await playbookInitializer.InitializeAsync();

    var dataset = scope.ServiceProvider.GetRequiredService<IDatasetService>();
    await dataset.EnsureLoadedAsync();
}

app.UseForwardedHeaders();

app.UseSwagger();
app.UseSwaggerUI();

// Serve the built React single-page app from wwwroot when present. Static assets are
// served before authentication so the shell can load; API routes remain protected.
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseCors(CorsPolicy);
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "IncidentIntelligence.Api", utc = DateTime.UtcNow }))
    .AllowAnonymous();

// SPA fallback: any unmatched, non-API path returns index.html so client-side
// routing works. API controllers and /health are matched above this fallback.
app.MapFallbackToFile("index.html").AllowAnonymous();

app.Run();
