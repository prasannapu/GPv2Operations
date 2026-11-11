using IncidentIntelligence.Domain.Enums;

namespace IncidentIntelligence.Domain.Entities;

/// <summary>
/// A ServiceNow-style support incident enriched with AI-derived analytics.
/// </summary>
public class Incident
{
    public int Id { get; set; }

    public string IncidentNumber { get; set; } = string.Empty;

    public string ShortDescription { get; set; } = string.Empty;

    public string BusinessCategory { get; set; } = string.Empty;

    public string ResolutionCategory { get; set; } = string.Empty;

    public string AssignmentGroup { get; set; } = string.Empty;

    /// <summary>ServiceNow <c>opened_by</c> — the person who raised the ticket.</summary>
    public string OpenedBy { get; set; } = string.Empty;

    public IncidentPriority Priority { get; set; } = IncidentPriority.Moderate;

    public IncidentStatus Status { get; set; } = IncidentStatus.Closed;

    public DateTime OpenedDate { get; set; }

    public DateTime? ClosedDate { get; set; }

    public bool IsCritical { get; set; }

    public bool IsReopened { get; set; }

    public string ResolutionNotes { get; set; } = string.Empty;

    public string ClosureNotes { get; set; } = string.Empty;

    public List<WorkNoteEntry> WorkNotes { get; set; } = new();

    // ---- AI-derived analytics (computed during enrichment) ----

    /// <summary>Automation suitability score, 0-100.</summary>
    public double AutomationScore { get; set; }

    /// <summary>Similarity cluster id used by the clustering module.</summary>
    public int ClusterId { get; set; }

    /// <summary>Human-readable similarity cluster name.</summary>
    public string SimilarityCluster { get; set; } = string.Empty;

    /// <summary>Detected root-cause pattern used by the RCA module.</summary>
    public string RcaPattern { get; set; } = string.Empty;

    /// <summary>Estimated manual effort in hours to resolve one occurrence.</summary>
    public double EffortHours { get; set; }

    /// <summary>Resolution duration in hours.</summary>
    public double ResolutionHours { get; set; }

    public DateTime? UpdatedDate { get; set; }
}
