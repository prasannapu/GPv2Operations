namespace IncidentIntelligence.Application.Models;

public class CopilotRequest
{
    public string Message { get; set; } = string.Empty;
    public List<CopilotMessage> History { get; set; } = new();
}

public class CopilotMessage
{
    public string Role { get; set; } = "user";
    public string Content { get; set; } = string.Empty;
}

public class CopilotResponseDto
{
    public string Reply { get; init; } = string.Empty;
    public IReadOnlyList<string> FollowUps { get; init; } = Array.Empty<string>();
    public IReadOnlyList<CopilotMetricDto> Metrics { get; init; } = Array.Empty<CopilotMetricDto>();
    public IReadOnlyList<CopilotTableDto> Tables { get; init; } = Array.Empty<CopilotTableDto>();
    public string Intent { get; init; } = "unknown";
    public DateTime GeneratedAt { get; init; } = DateTime.UtcNow;
}

public class CopilotMetricDto
{
    public string Label { get; init; } = string.Empty;
    public string Value { get; init; } = string.Empty;
}

public class CopilotTableDto
{
    public string Title { get; init; } = string.Empty;
    public IReadOnlyList<string> Columns { get; init; } = Array.Empty<string>();
    public IReadOnlyList<IReadOnlyList<string>> Rows { get; init; } = Array.Empty<IReadOnlyList<string>>();
}
