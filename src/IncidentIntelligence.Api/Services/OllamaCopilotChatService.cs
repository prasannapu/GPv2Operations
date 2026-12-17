using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Application.Models;
using Microsoft.Extensions.Configuration;

namespace IncidentIntelligence.Api.Services;

public sealed class OllamaCopilotChatService(
    HttpClient httpClient,
    IConfiguration configuration,
    ICopilotService analytics,
    IInvestigationPlaybookLibrary playbooks,
    ILogger<OllamaCopilotChatService> logger) : ICopilotChatService
{
    private const int MaxOutputTokens = 160;
    private readonly string _model = configuration["Copilot:Ollama:Model"] ?? "qwen2.5:3b";

    public async Task<CopilotChatResponse> AskAsync(
        CopilotChatRequest request,
        CancellationToken cancellationToken = default)
    {
        var message = request.Message.Trim();
        var matchedPlaybooks = playbooks.Search(message, limit: 2);
        var analyticsContext = string.Empty;
        IReadOnlyList<string> followUps = [];
        if (CopilotChatGrounding.NeedsIncidentAnalytics(message))
        {
            var analyticsResult = await analytics.AskAsync(
                new CopilotRequest { Message = message },
                cancellationToken);
            analyticsContext = CopilotChatGrounding.BuildAnalyticsContext(analyticsResult);
            followUps = analyticsResult.FollowUps.Take(4).ToArray();
        }

        var messages = CopilotChatGrounding.BuildMessages(
            request,
            message,
            CopilotChatGrounding.BuildContext(matchedPlaybooks, analyticsContext));

        OllamaResponse? completion;
        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                "api/chat",
                new OllamaRequest(
                    _model,
                    messages,
                    false,
                    new OllamaOptions(0.25, 4096, MaxOutputTokens)),
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var providerError = await response.Content.ReadAsStringAsync(cancellationToken);
                logger.LogWarning(
                    "Ollama returned HTTP {StatusCode} for the Copilot request: {ProviderError}",
                    (int)response.StatusCode,
                    CopilotChatGrounding.Truncate(providerError, 500));
                throw new CopilotProviderUnavailableException();
            }

            completion = await response.Content.ReadFromJsonAsync<OllamaResponse>(
                cancellationToken: cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "Could not connect to the configured local Ollama service.");
            throw new CopilotProviderUnavailableException();
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "The local Ollama service timed out.");
            throw new CopilotProviderUnavailableException();
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "Ollama returned an unreadable Copilot response.");
            throw new CopilotProviderUnavailableException();
        }

        var reply = completion?.Message?.Content?.Trim();
        if (string.IsNullOrWhiteSpace(reply))
        {
            logger.LogWarning("Ollama returned an empty Copilot response.");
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
            var analyticsResult = await analytics.AskAsync(
                new CopilotRequest { Message = message },
                cancellationToken);
            analyticsContext = CopilotChatGrounding.BuildAnalyticsContext(analyticsResult);
            followUps = analyticsResult.FollowUps.Take(4).ToArray();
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

        using var providerRequest = new HttpRequestMessage(HttpMethod.Post, "api/chat")
        {
            Content = JsonContent.Create(new OllamaRequest(
                _model,
                messages,
                true,
                new OllamaOptions(0.25, 4096, MaxOutputTokens)))
        };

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
            logger.LogWarning(exception, "Could not connect to the configured local Ollama service.");
            throw new CopilotProviderUnavailableException();
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "The local Ollama service timed out.");
            throw new CopilotProviderUnavailableException();
        }

        using (providerResponse)
        {
            if (!providerResponse.IsSuccessStatusCode)
            {
                var providerError = await providerResponse.Content.ReadAsStringAsync(cancellationToken);
                logger.LogWarning(
                    "Ollama returned HTTP {StatusCode} for the Copilot stream: {ProviderError}",
                    (int)providerResponse.StatusCode,
                    CopilotChatGrounding.Truncate(providerError, 500));
                throw new CopilotProviderUnavailableException();
            }

            await using var modelStream = await providerResponse.Content.ReadAsStreamAsync(responseToken);
            using var reader = new StreamReader(modelStream);
            var hasReply = false;
            while (true)
            {
                string? line;
                try
                {
                    line = await reader.ReadLineAsync(responseToken);
                }
                catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
                {
                    logger.LogWarning(exception, "The local Ollama response timed out while generating text.");
                    throw new CopilotProviderUnavailableException();
                }

                if (line is null) break;
                if (string.IsNullOrWhiteSpace(line)) continue;

                using var document = JsonDocument.Parse(line);
                var root = document.RootElement;
                if (root.TryGetProperty("error", out var errorElement))
                {
                    logger.LogWarning(
                        "Ollama returned a stream error: {ProviderError}",
                        CopilotChatGrounding.Truncate(errorElement.GetString() ?? "Unknown provider error.", 500));
                    throw new CopilotProviderUnavailableException();
                }

                if (root.TryGetProperty("message", out var messageElement)
                    && messageElement.TryGetProperty("content", out var contentElement))
                {
                    var text = contentElement.GetString();
                    if (!string.IsNullOrEmpty(text))
                    {
                        hasReply = true;
                        yield return new CopilotChatStreamEvent("token", Text: text);
                    }
                }

                if (root.TryGetProperty("done", out var doneElement) && doneElement.GetBoolean())
                    break;
            }

            if (!hasReply)
            {
                logger.LogWarning("Ollama completed a Copilot stream without returning text.");
                throw new CopilotProviderUnavailableException();
            }

            yield return new CopilotChatStreamEvent("done");
        }
    }

    private sealed record OllamaRequest(
        string Model,
        IReadOnlyList<CopilotChatMessage> Messages,
        bool Stream,
        OllamaOptions Options);

    private sealed record OllamaOptions(
        double Temperature,
        [property: JsonPropertyName("num_ctx")] int ContextLength,
        [property: JsonPropertyName("num_predict")] int MaxOutputTokens);

    private sealed record OllamaResponse(OllamaChatMessage? Message);

    private sealed record OllamaChatMessage(string? Content);
}

public sealed class CopilotProviderUnavailableException()
    : Exception("The configured Copilot provider is unavailable.")
{
}
