namespace IncidentIntelligence.Application.Models;

public class AutomationOpportunityDto
{
    public string Key { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string Cluster { get; init; } = string.Empty;
    public int Frequency { get; init; }
    public IReadOnlyList<string> CommonManualSteps { get; init; } = Array.Empty<string>();
    public double EstimatedHoursSavedPerMonth { get; init; }
    public double EstimatedCostSavedPerMonth { get; init; }
    public double AutomationScore { get; init; }
    public string Confidence { get; init; } = string.Empty;
    public string Priority { get; init; } = string.Empty;
    public string BusinessImpact { get; init; } = "Medium";
    public double EffortToAutomateWeeks { get; init; }
    public string RecommendedApproach { get; init; } = string.Empty;
    public IReadOnlyList<string> SampleIncidents { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> RelatedTechnologies { get; init; } = Array.Empty<string>();

    /// <summary>The recurring phrase detected in the notes that triggered this opportunity.</summary>
    public string DetectedFrom { get; init; } = string.Empty;

    /// <summary>Average manual effort per occurrence, measured from the notes themselves.</summary>
    public double AvgEffortHours { get; init; }

    /// <summary>Share of occurrences resolved by a human rather than a code fix.</summary>
    public double ManualShare { get; init; }

    public double WorkflowSimilarity { get; init; }

    /// <summary>
    /// Concrete automation ideas for this category, selected from the actual ticket text
    /// (work notes, resolution and closure notes). Each idea is backed by the number of
    /// occurrences that show the pattern, so leadership sees exactly what to automate.
    /// </summary>
    public IReadOnlyList<AutomationIdeaDto> SpecificAutomations { get; init; } = Array.Empty<AutomationIdeaDto>();

    /// <summary>Overall build readiness for this category: Ready / Partially ready / Needs validation.</summary>
    public string PlatformReadiness { get; init; } = string.Empty;

    /// <summary>What still needs a business / platform answer before this can be built.</summary>
    public IReadOnlyList<string> OpenQuestions { get; init; } = Array.Empty<string>();
}

/// <summary>One concrete automation idea derived from the recurring text in a category.</summary>
public class AutomationIdeaDto
{
    public string Title { get; init; } = string.Empty;
    public string Detail { get; init; } = string.Empty;

    /// <summary>How many tickets in the category show this pattern (the evidence).</summary>
    public int EvidenceCount { get; init; }

    /// <summary>Systems this automation touches (from the documented platform landscape).</summary>
    public IReadOnlyList<string> Systems { get; init; } = Array.Empty<string>();

    /// <summary>Documented integration path it would use.</summary>
    public string Integration { get; init; } = string.Empty;

    /// <summary>Ready / Needs validation / Blocked - business input.</summary>
    public string Readiness { get; init; } = string.Empty;

    /// <summary>Sanctioned tooling that would build it.</summary>
    public IReadOnlyList<string> Tools { get; init; } = Array.Empty<string>();

    /// <summary>Caveat or prerequisite distilled from the platform documentation.</summary>
    public string Note { get; init; } = string.Empty;
}

public class AutomationPortfolioDto
{
    public IReadOnlyList<AutomationOpportunityDto> Opportunities { get; init; } = Array.Empty<AutomationOpportunityDto>();
    public int TotalOpportunities { get; init; }
    public double TotalHoursSavedPerMonth { get; init; }
    public double TotalCostSavedPerMonth { get; init; }
    public double AverageAutomationScore { get; init; }
}
