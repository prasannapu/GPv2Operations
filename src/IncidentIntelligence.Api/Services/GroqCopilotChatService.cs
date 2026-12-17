using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Application.Models;
using Microsoft.Extensions.Configuration;

namespace IncidentIntelligence.Api.Services;

public sealed class GroqCopilotChatService(
    HttpClient httpClient,
    IConfiguration configuration,
    ICopilotService analytics,
    IInvestigationPlaybookLibrary playbooks,
    ILogger<GroqCopilotChatService> logger) : ICopilotChatService
{
    private const int MaxOutputTokens = 300;
    private readonly string _apiKey = configuration["Copilot:Groq:ApiKey"]
        ?? throw new InvalidOperationException("Copilot:Groq:ApiKey must be configured when using the Groq provider.");
    private readonly string _model = configuration["Copilot:Groq:Model"] ?? "llama-3.3-70b-versatile";

    public async Task<CopilotChatResponse> AskAsync(
        CopilotChatRequest request,
        CancellationToken cancellationToken = default)
    {
        var message = request.Message.Trim();
        var matchedPlaybooks = playbooks.Search(message, limit: 2);
        var (analyticsContext, followUps) = await GetAnalyticsContextAsync(message, cancellationToken);
        var messages = CopilotChatGrounding.BuildMessages(
            request,
            message,
            CopilotChatGrounding.BuildContext(matchedPlaybooks, analyticsContext));

        GroqResponse? completion;
        try
        {
            using var providerRequest = CreateRequest(messages, stream: false);
            using var response = await httpClient.SendAsync(providerRequest, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var providerError = await response.Content.ReadAsStringAsync(cancellationToken);
                logger.LogWarning(
                    "Groq returned HTTP {StatusCode} for the Copilot request: {ProviderError}",
                    (int)response.StatusCode,
                    CopilotChatGrounding.Truncate(providerError, 500));
                throw new CopilotProviderUnavailableException();
            }

            completion = await response.Content.ReadFromJsonAsync<GroqResponse>(
                cancellationToken: cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "Could not connect to the configured Groq service.");
            throw new CopilotProviderUnavailableException();
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "The Groq Copilot request timed out.");
            throw new CopilotProviderUnavailableException();
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "Groq returned an unreadable Copilot response.");
            throw new CopilotProviderUnavailableException();
        }

        var reply = completion?.Choices?.FirstOrDefault()?.Message?.Content?.Trim();
        if (string.IsNullOrWhiteSpace(reply))
        {
            logger.LogWarning("Groq returned an empty Copilot response.");
            throw new CopilotProviderUnavailableException();
        }

        return new CopilotChatResponse(
            reply,
            _model,
            CopilotChatGrounding.BuildSources(matchedPlaybooks, analyticsContext),
            followUps);
    }

    public async IAsyncEnumerable<CopilotChatStreamEvent> StreamAsync(
        CopilotChatRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var message = request.Message.Trim();
        var matchedPlaybooks = playbooks.Search(message, limit: 2);
        var includeAnalytics = CopilotChatGrounding.NeedsIncidentAnalytics(message);
        yield return new CopilotChatStreamEvent(
            "metadata",
            Model: _model,
            Sources: CopilotChatGrounding.BuildSources(matchedPlaybooks, string.Empty));

        var analyticsContext = string.Empty;
        IReadOnlyList<string> followUps = [];
        if (includeAnalytics)
        {
            (analyticsContext, followUps) = await GetAnalyticsContextAsync(message, cancellationToken);
        }

        var messages = CopilotChatGrounding.BuildMessages(
            request,
            message,
            CopilotChatGrounding.BuildContext(matchedPlaybooks, analyticsContext));
        var sources = CopilotChatGrounding.BuildSources(matchedPlaybooks, analyticsContext);
        if (includeAnalytics)
        {
            yield return new CopilotChatStreamEvent(
                "metadata",
                Model: _model,
                Sources: sources,
                FollowUps: followUps);
        }

        using var providerRequest = CreateRequest(messages, stream: true);
        using var responseTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        responseTimeout.CancelAfter(TimeSpan.FromSeconds(90));
        var responseToken = responseTimeout.Token;
        HttpResponseMessage providerResponse;
        try
        {
            providerResponse = await httpClient.SendAsync(
                providerRequest,
                HttpCompletionOption.ResponseHeadersRead,
                responseToken);
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "Could not connect to the configured Groq service.");
            throw new CopilotProviderUnavailableException();
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "The Groq Copilot stream timed out.");
            throw new CopilotProviderUnavailableException();
        }

        using (providerResponse)
        {
            if (!providerResponse.IsSuccessStatusCode)
            {
                var providerError = await providerResponse.Content.ReadAsStringAsync(responseToken);
                logger.LogWarning(
                    "Groq returned HTTP {StatusCode} for the Copilot stream: {ProviderError}",
                    (int)providerResponse.StatusCode,
                    CopilotChatGrounding.Truncate(providerError, 500));
                throw new CopilotProviderUnavailableException();
            }

            await using var modelStream = await providerResponse.Content.ReadAsStreamAsync(responseToken);
            using var reader = new StreamReader(modelStream);
            var hasReply = false;
            var receivedDone = false;
            while (true)
            {
                string? line;
                try
                {
                    line = await reader.ReadLineAsync(responseToken);
                }
                catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
                {
                    logger.LogWarning(exception, "The Groq response timed out while generating text.");
                    throw new CopilotProviderUnavailableException();
                }

                if (line is null) break;
                if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;

                var payload = line[5..].Trim();
                if (payload == "[DONE]")
                {
                    receivedDone = true;
                    break;
                }

                if (string.IsNullOrWhiteSpace(payload)) continue;
                using var document = JsonDocument.Parse(payload);
                var root = document.RootElement;
                if (root.TryGetProperty("error", out var errorElement))
                {
                    logger.LogWarning(
                        "Groq returned a stream error: {ProviderError}",
                        CopilotChatGrounding.Truncate(errorElement.GetRawText(), 500));
                    throw new CopilotProviderUnavailableException();
                }

                if (!root.TryGetProperty("choices", out var choices)
                    || choices.ValueKind != JsonValueKind.Array
                    || choices.GetArrayLength() == 0)
                    continue;

                var choice = choices[0];
                if (choice.TryGetProperty("delta", out var delta)
                    && delta.TryGetProperty("content", out var content)
                    && content.ValueKind == JsonValueKind.String)
                {
                    var text = content.GetString();
                    if (!string.IsNullOrEmpty(text))
                    {
                        hasReply = true;
                        yield return new CopilotChatStreamEvent("token", Text: text);
                    }
                }
            }

            if (!hasReply || !receivedDone)
            {
                logger.LogWarning(
                    "Groq ended a Copilot stream without completing a text response. Text received: {HasReply}; completion marker received: {ReceivedDone}.",
                    hasReply,
                    receivedDone);
                throw new CopilotProviderUnavailableException();
            }

            yield return new CopilotChatStreamEvent("done");
        }
    }

    private async Task<(string Context, IReadOnlyList<string> FollowUps)> GetAnalyticsContextAsync(
        string message,
        CancellationToken cancellationToken)
    {
        if (!CopilotChatGrounding.NeedsIncidentAnalytics(message))
            return (string.Empty, []);

        var result = await analytics.AskAsync(
            new CopilotRequest { Message = message },
            cancellationToken);
        return (
            CopilotChatGrounding.BuildAnalyticsContext(result),
            result.FollowUps.Take(4).ToArray());
    }

    private HttpRequestMessage CreateRequest(IReadOnlyList<CopilotChatMessage> messages, bool stream)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
        {
            Content = JsonContent.Create(new GroqRequest(_model, messages, stream, MaxOutputTokens, 0.25))
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        if (stream)
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        return request;
    }

    private sealed record GroqRequest(
        string Model,
        IReadOnlyList<CopilotChatMessage> Messages,
        bool Stream,
        [property: JsonPropertyName("max_tokens")] int MaxTokens,
        double Temperature);

    private sealed record GroqResponse(IReadOnlyList<GroqChoice>? Choices);

    private sealed record GroqChoice(GroqMessage? Message);

    private sealed record GroqMessage(string? Content);
}
