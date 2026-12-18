using System.ComponentModel.DataAnnotations;

namespace IncidentIntelligence.Application.Models;

/// <summary>Message and bounded conversation history sent to the GPv2 Copilot.</summary>
public sealed record CopilotChatRequest
{
    [Required, StringLength(2000, MinimumLength = 2)]
    public required string Message { get; init; }

    [Required, MaxLength(8)]
    public IReadOnlyList<CopilotChatTurn> History { get; init; } = [];
}

/// <summary>A prior user or assistant message included for conversational context.</summary>
public sealed record CopilotChatTurn
{
    [Required, RegularExpression("^(user|assistant)$")]
    public required string Role { get; init; }

    [Required, StringLength(2000, MinimumLength = 1)]
    public required string Content { get; init; }
}

/// <summary>A knowledge or analytics source used to ground a Copilot response.</summary>
public sealed record CopilotChatSource(
    string Reference,
    string Title,
    string Kind,
    string? ArticleNumber = null,
    string? ArticleVersion = null);

/// <summary>Grounded Copilot response with suggested next questions.</summary>
public sealed record CopilotChatResponse(
    string Reply,
    string Model,
    IReadOnlyList<CopilotChatSource> Sources,
    IReadOnlyList<string> FollowUps);

/// <summary>One metadata, text, completion, or error event from a streaming chat response.</summary>
public sealed record CopilotChatStreamEvent(
    string Type,
    string? Text = null,
    string? Model = null,
    IReadOnlyList<CopilotChatSource>? Sources = null,
    IReadOnlyList<string>? FollowUps = null,
    string? Error = null);
