using IncidentIntelligence.Application;
using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Infrastructure;
using IncidentIntelligence.Api.Authentication;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

var username = builder.Configuration["Authentication:Username"]?.Trim();
var password = builder.Configuration["Authentication:Password"];
if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password) || password.Length < 12)
{
    throw new InvalidOperationException(
        "Configure Authentication:Username and Authentication:Password (at least 12 characters) using user-secrets or deployment environment variables.");
}

builder.Services.AddSingleton<ILocalAuthenticationService>(
    new LocalAuthenticationService(username, password));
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

// The demo auto-loads the bundled ServiceNow export so real data is present on first run.
var seedPath = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", "..", "data", "tasks.csv"));
builder.Services.AddApplication(options => options.SeedFilePath = seedPath);

var connectionString = builder.Configuration.GetConnectionString("Default")
                       ?? "Data Source=gpv2-incidents.db";
builder.Services.AddInfrastructure(connectionString);

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var initializer = scope.ServiceProvider.GetRequiredService<IncidentDbInitializer>();
    await initializer.InitializeAsync();

    var dataset = scope.ServiceProvider.GetRequiredService<IDatasetService>();
    await dataset.EnsureLoadedAsync();
}

app.UseSwagger();
app.UseSwaggerUI();

app.UseCors(CorsPolicy);
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/", () => Results.Redirect("/swagger")).AllowAnonymous();
app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "IncidentIntelligence.Api", utc = DateTime.UtcNow }))
    .AllowAnonymous();

app.Run();
