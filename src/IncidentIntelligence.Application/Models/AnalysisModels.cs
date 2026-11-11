namespace IncidentIntelligence.Application.Models;

/// <summary>Transparency view: how the AI turns raw rows into executive insight.</summary>
public class InsightPipelineDto
{
    public string Source { get; init; } = string.Empty;
    public int IncidentsProcessed { get; init; }
    public double MonthsCovered { get; init; }
    public int PatternsIdentified { get; init; }
    public double OverallConfidence { get; init; }
    public string Explanation { get; init; } = string.Empty;
    public IReadOnlyList<PipelineStageDto> Stages { get; init; } = Array.Empty<PipelineStageDto>();
    public DateTime GeneratedAt { get; init; } = DateTime.UtcNow;
}

public class PipelineStageDto
{
    public string Key { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public int Processed { get; init; }
    public double PatternsFound { get; init; }
    public double Confidence { get; init; }
    public string Evidence { get; init; } = string.Empty;
}

/// <summary>Polished leadership read-out produced on demand for the CEO demo moment.</summary>
public class LeadershipSummaryDto
{
    public string Title { get; init; } = string.Empty;
    public string Intro { get; init; } = string.Empty;
    public IReadOnlyList<string> KeyFindings { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> PotentialBenefits { get; init; } = Array.Empty<string>();
    public double EstimatedQuarterlySavingsHours { get; init; }
    public double EstimatedQuarterlySavingsCost { get; init; }
    public string RecommendedNextStep { get; init; } = string.Empty;
    public double ReopenRate { get; init; }
    public DateTime GeneratedAt { get; init; } = DateTime.UtcNow;
}

/// <summary>Provenance of the loaded dataset plus the headline analysis statistics.</summary>
public class DatasetStatusDto
{
    public string Name { get; init; } = string.Empty;
    public string Source { get; init; } = string.Empty;
    public string? FileName { get; init; }
    public int Incidents { get; init; }
    public double Months { get; init; }
    public string Period { get; init; } = string.Empty;
    public DateTime ImportedAt { get; init; }
    public int AutomationOpportunities { get; init; }
    public int Clusters { get; init; }
    public int Patterns { get; init; }
    public int WorkNoteEntries { get; init; }
    public double ClassificationConfidence { get; init; }
}
