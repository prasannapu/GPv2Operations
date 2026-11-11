namespace IncidentIntelligence.Application.Models;

public class IncidentQuery
{
    public string? Search { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public string? Category { get; set; }
    public string? Group { get; set; }
    public string? Priority { get; set; }
    public string? ResolutionType { get; set; }
    public string? Status { get; set; }
    public string? Cluster { get; set; }
    public string? SortBy { get; set; } = "opened";
    public string? SortDir { get; set; } = "desc";
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public class IncidentListItemDto
{
    public int Id { get; init; }
    public string IncidentNumber { get; init; } = string.Empty;
    public string ShortDescription { get; init; } = string.Empty;
    public string BusinessCategory { get; init; } = string.Empty;
    public string ResolutionCategory { get; init; } = string.Empty;
    public string AssignmentGroup { get; init; } = string.Empty;
    public string Priority { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public double AutomationScore { get; init; }
    public string SimilarityCluster { get; init; } = string.Empty;
    public int ClusterId { get; init; }
    public string RcaPattern { get; init; } = string.Empty;
    public DateTime OpenedDate { get; init; }
    public DateTime? ClosedDate { get; init; }
    public double ResolutionHours { get; init; }
    public bool IsCritical { get; init; }
    public bool IsReopened { get; init; }
}

public class IncidentDetailDto : IncidentListItemDto
{
    public string ResolutionNotes { get; init; } = string.Empty;
    public string ClosureNotes { get; init; } = string.Empty;
    public IReadOnlyList<WorkNoteDto> WorkNotes { get; init; } = Array.Empty<WorkNoteDto>();
    public string AiSummary { get; init; } = string.Empty;
    public string SuggestedRca { get; init; } = string.Empty;
    public double EffortHours { get; init; }
}

public class WorkNoteDto
{
    public DateTime Timestamp { get; init; }
    public string Author { get; init; } = string.Empty;
    public string Entry { get; init; } = string.Empty;
    public string Kind { get; init; } = "Work";
}

public class IncidentFilterOptionsDto
{
    public IReadOnlyList<string> Categories { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Groups { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Priorities { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Resolutions { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Statuses { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Clusters { get; init; } = Array.Empty<string>();
}
