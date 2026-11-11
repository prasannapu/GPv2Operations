using System.ComponentModel.DataAnnotations;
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
    ILocalAuthenticationService authentication,
    IAntiforgery antiforgery) : ControllerBase
{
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

    /// <summary>Returns the currently authenticated application user.</summary>
    [HttpGet("me")]
    public ActionResult<AuthenticatedUserResponse> Me()
        => Ok(new AuthenticatedUserResponse(User.Identity?.Name ?? authentication.Username));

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
