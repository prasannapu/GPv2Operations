namespace IncidentIntelligence.Application.Models;

public class DashboardSummaryDto
{
    public IReadOnlyList<KpiDto> Kpis { get; init; } = Array.Empty<KpiDto>();
    public IReadOnlyList<MonthlyTrendPoint> MonthlyTrend { get; init; } = Array.Empty<MonthlyTrendPoint>();
    public IReadOnlyList<CategoryDistributionPoint> CategoryDistribution { get; init; } = Array.Empty<CategoryDistributionPoint>();
    public IReadOnlyList<ResolutionBreakdownPoint> ResolutionBreakdown { get; init; } = Array.Empty<ResolutionBreakdownPoint>();
    public IReadOnlyList<HeatmapPoint> Heatmap { get; init; } = Array.Empty<HeatmapPoint>();
    public IReadOnlyList<RcaPatternPoint> TopRcaPatterns { get; init; } = Array.Empty<RcaPatternPoint>();
    public string CeoSummary { get; init; } = string.Empty;
    public IReadOnlyList<string> Highlights { get; init; } = Array.Empty<string>();
    public DateTime GeneratedAt { get; init; } = DateTime.UtcNow;

    // ---- executive headline figures ----
    public string Source { get; init; } = string.Empty;
    public double MonthsCovered { get; init; }
    public int AutomationOpportunities { get; init; }
    public string TopRecurringIssue { get; init; } = string.Empty;
    public int TopRecurringIssueCount { get; init; }
    public double TopRecurringIssueSimilarity { get; init; }
    public double SavingsMonthlyHours { get; init; }
    public double SavingsQuarterlyHours { get; init; }
    public double SavingsQuarterlyCost { get; init; }
    public double VolumeTrendPercent { get; init; }
    public string VolumeTrendLabel { get; init; } = string.Empty;
    public string TopBusinessCategory { get; init; } = string.Empty;
    public double TopBusinessCategoryShare { get; init; }

    // ---- executive KPI figures ----
    /// <summary>Share of incidents that match a detected recurring workflow (0–100).</summary>
    public double KnowledgeCoverage { get; init; }
    public int WorkflowsCovered { get; init; }
    public int PatternCount { get; init; }
    public int HighPriorityCount { get; init; }
    public int ActiveUsers { get; init; }
    public IReadOnlyList<KnowledgeGapPoint> KnowledgeGaps { get; init; } = Array.Empty<KnowledgeGapPoint>();
}

public class KnowledgeGapPoint
{
    public string Topic { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public int Incidents { get; init; }
    public string Status { get; init; } = string.Empty;
    public int OpenQuestions { get; init; }
    public string Detail { get; init; } = string.Empty;
}

public class KpiDto
{
    public string Key { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    public double Value { get; init; }
    public string DisplayValue { get; init; } = string.Empty;
    public string? Subtitle { get; init; }
    public string? Delta { get; init; }
    public string Tone { get; init; } = "primary";
    public string? Trend { get; init; }
}

public class MonthlyTrendPoint
{
    public string Month { get; init; } = string.Empty;
    public int Total { get; init; }
    public int Critical { get; init; }
    public int Reopened { get; init; }
    public int Resolved { get; init; }
}

public class CategoryDistributionPoint
{
    public string Category { get; init; } = string.Empty;
    public int Count { get; init; }
    public double Percentage { get; init; }
}

public class ResolutionBreakdownPoint
{
    public string Resolution { get; init; } = string.Empty;
    public int Count { get; init; }
}

public class HeatmapPoint
{
    public string Day { get; init; } = string.Empty;
    public int Hour { get; init; }
    public int Count { get; init; }
}

public class RcaPatternPoint
{
    public string Pattern { get; init; } = string.Empty;
    public int Count { get; init; }
    public double Percentage { get; init; }
}
