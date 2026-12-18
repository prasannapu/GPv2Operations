using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IncidentIntelligence.Api.Authentication;

public interface ISupabaseAccessTokenValidator
{
    Task<SupabaseAuthenticatedUser?> ValidateAsync(string accessToken, CancellationToken cancellationToken);
}

public sealed record SupabaseAuthenticatedUser(string Id, string Email);

public sealed class SupabaseAccessTokenValidator(
    HttpClient httpClient,
    IConfiguration configuration) : ISupabaseAccessTokenValidator
{
    public async Task<SupabaseAuthenticatedUser?> ValidateAsync(
        string accessToken,
        CancellationToken cancellationToken)
    {
        var endpoint = CreateUserEndpoint(configuration["Supabase:Url"]);
        var publishableKey = configuration["Supabase:PublishableKey"];
        if (string.IsNullOrWhiteSpace(publishableKey))
            throw new InvalidOperationException("Supabase authentication is not configured.");

        using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
        request.Headers.TryAddWithoutValidation("apikey", publishableKey);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            return null;

        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException(
                "Supabase Auth user validation failed.",
                null,
                response.StatusCode);

        SupabaseUserResponse? user;
        try
        {
            user = await response.Content.ReadFromJsonAsync<SupabaseUserResponse>(
                cancellationToken: cancellationToken);
        }
        catch (JsonException exception)
        {
            throw new HttpRequestException("Supabase Auth returned an invalid user response.", exception);
        }

        if (user is null || string.IsNullOrWhiteSpace(user.Id) || string.IsNullOrWhiteSpace(user.Email))
            throw new HttpRequestException("Supabase Auth returned an incomplete user response.");

        return new SupabaseAuthenticatedUser(user.Id, user.Email);
    }

    internal static Uri CreateUserEndpoint(string? configuredUrl)
    {
        if (string.IsNullOrWhiteSpace(configuredUrl)
            || !Uri.TryCreate(configuredUrl.Trim(), UriKind.Absolute, out var configuredUri)
            || (configuredUri.Scheme != Uri.UriSchemeHttps && !configuredUri.IsLoopback))
            throw new InvalidOperationException(
                "Supabase:Url must be an HTTPS project base URL (loopback HTTP is allowed for development).");

        var path = configuredUri.AbsolutePath.TrimEnd('/');
        if (path.Equals("/rest/v1", StringComparison.OrdinalIgnoreCase))
            path = string.Empty;
        if (!string.IsNullOrEmpty(path) || !string.IsNullOrEmpty(configuredUri.Query)
            || !string.IsNullOrEmpty(configuredUri.Fragment))
            throw new InvalidOperationException(
                "Supabase:Url must be the project base URL without a path, query, or fragment.");

        var baseUri = new UriBuilder(configuredUri) { Path = "/" }.Uri;
        return new Uri(baseUri, "auth/v1/user");
    }

    private sealed record SupabaseUserResponse(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("email")] string? Email);
}
