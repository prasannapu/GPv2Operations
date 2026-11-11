namespace IncidentIntelligence.Application.Models;

public class ExecutiveInsightsDto
{
    public OperationalHealthDto Health { get; init; } = new();
    public IReadOnlyList<RecurringIncidentDto> TopRecurringIncidents { get; init; } = Array.Empty<RecurringIncidentDto>();
    public IReadOnlyList<RiskAreaDto> TopRiskAreas { get; init; } = Array.Empty<RiskAreaDto>();
    public IReadOnlyList<RoadmapItemDto> AutomationRoadmap { get; init; } = Array.Empty<RoadmapItemDto>();
    public IReadOnlyList<StrategyCardDto> StrategyCards { get; init; } = Array.Empty<StrategyCardDto>();
    public DateTime GeneratedAt { get; init; } = DateTime.UtcNow;
}

public class OperationalHealthDto
{
    public double HealthScore { get; init; }
    public string Rating { get; init; } = string.Empty;
    public string Narrative { get; init; } = string.Empty;
    public double AvgResolutionHours { get; init; }
    public double ReopenRate { get; init; }
    public double CriticalRate { get; init; }
    public double SlaAttainment { get; init; }
    public IReadOnlyList<MetricDelta> MonthOverMonth { get; init; } = Array.Empty<MetricDelta>();
    public string TopPattern { get; init; } = string.Empty;
    public int PatternCount { get; init; }
    public double WorkflowCoverage { get; init; }
}

public class MetricDelta
{
    public string Label { get; init; } = string.Empty;
    public double CurrentValue { get; init; }
    public double PreviousValue { get; init; }
    public double ChangePercent { get; init; }
    public string Direction { get; init; } = "flat";
}

public class RecurringIncidentDto
{
    public string Pattern { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public int Occurrences { get; init; }
    public double AutomationScore { get; init; }
    public string Trend { get; init; } = "stable";
}

public class RiskAreaDto
{
    public string Area { get; init; } = string.Empty;
    public string Risk { get; init; } = "Medium";
    public double Score { get; init; }
    public string Rationale { get; init; } = string.Empty;
}

public class RoadmapItemDto
{
    public string Phase { get; init; } = string.Empty;
    public string Timeline { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Impact { get; init; } = "High";
    public string Effort { get; init; } = "Low";
    public string Priority { get; init; } = "P1";
    public double EstimatedHoursSaved { get; init; }
    public IReadOnlyList<string> Deliverables { get; init; } = Array.Empty<string>();
}

public class StrategyCardDto
{
    public string Title { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string Impact { get; init; } = "High";
    public string Effort { get; init; } = "Low";
    public string Priority { get; init; } = "P1";
    public string Summary { get; init; } = string.Empty;
    public IReadOnlyList<string> Actions { get; init; } = Array.Empty<string>();
    public double EstimatedHoursSaved { get; init; }
    public double Confidence { get; init; }
}
