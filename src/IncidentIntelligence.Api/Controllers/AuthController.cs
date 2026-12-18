using System.ComponentModel.DataAnnotations;
using System.Net.Http.Headers;
using System.Security.Claims;
using IncidentIntelligence.Api.Authentication;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IncidentIntelligence.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    IEnumerable<ILocalAuthenticationService> localAuthenticationServices,
    AuthenticationModeOptions authenticationModeOptions,
    ISupabaseAccessTokenValidator supabaseTokenValidator,
    IAntiforgery antiforgery) : ControllerBase
{
    private readonly ILocalAuthenticationService? _localAuthentication =
        localAuthenticationServices.SingleOrDefault();

    /// <summary>Provides an antiforgery token for subsequent state-changing requests.</summary>
    [AllowAnonymous]
    [HttpGet("csrf")]
    public ActionResult<CsrfTokenResponse> GetCsrfToken()
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);
        return Ok(new CsrfTokenResponse(tokens.RequestToken!));
    }

    /// <summary>Signs in using the configured internal application account.</summary>
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<AuthenticatedUserResponse>> Login(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        if (authenticationModeOptions.Mode != AuthenticationMode.Local)
            return StatusCode(StatusCodes.Status403Forbidden);

        var authentication = _localAuthentication
            ?? throw new InvalidOperationException("Local authentication is not configured.");
        if (!authentication.ValidateCredentials(request.Username, request.Password))
            return Unauthorized(new ProblemDetails { Title = "Invalid username or password." });

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, authentication.Username)],
            CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = false });

        return Ok(new AuthenticatedUserResponse(authentication.Username));
    }

    /// <summary>Exchanges a verified Supabase access token for the application cookie.</summary>
    [AllowAnonymous]
    [HttpPost("session")]
    public async Task<ActionResult<AuthenticatedUserResponse>> CreateSupabaseSession(
        CancellationToken cancellationToken)
    {
        if (!AuthenticationHeaderValue.TryParse(
                Request.Headers.Authorization.ToString(),
                out var authorization)
            || !string.Equals(authorization.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(authorization.Parameter))
            return Unauthorized(new ProblemDetails { Title = "A valid Supabase session is required." });

        SupabaseAuthenticatedUser? user;
        try
        {
            user = await supabaseTokenValidator.ValidateAsync(authorization.Parameter, cancellationToken);
        }
        catch (InvalidOperationException)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new ProblemDetails { Title = "Supabase authentication is not configured." });
        }
        catch (HttpRequestException)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new ProblemDetails { Title = "Supabase authentication is temporarily unavailable." });
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new ProblemDetails { Title = "Supabase authentication is temporarily unavailable." });
        }

        if (user is null)
            return Unauthorized(new ProblemDetails { Title = "The Supabase session is invalid or expired." });

        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id),
                new Claim(ClaimTypes.Name, user.Email),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim("sub", user.Id),
            ],
            CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = false });

        return Ok(new AuthenticatedUserResponse(user.Email));
    }

    /// <summary>Returns the currently authenticated application user.</summary>
    [HttpGet("me")]
    public ActionResult<AuthenticatedUserResponse> Me()
        => Ok(new AuthenticatedUserResponse(
            User.Identity?.Name ?? _localAuthentication?.Username ?? string.Empty));

    /// <summary>Ends the current application session.</summary>
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }
}

/// <summary>Credentials for the configured internal application account.</summary>
public sealed record LoginRequest
{
    [Required, StringLength(128)]
    public required string Username { get; init; }

    [Required, StringLength(256)]
    public required string Password { get; init; }
}

/// <summary>Authenticated application user details.</summary>
public sealed record AuthenticatedUserResponse(string Username);

/// <summary>Antiforgery request token required for state-changing API requests.</summary>
public sealed record CsrfTokenResponse(string RequestToken);
