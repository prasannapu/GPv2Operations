namespace IncidentIntelligence.Application.Models;

public class ClusterDto
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public int Size { get; init; }
    public string PrimaryCategory { get; init; } = string.Empty;
    public double AverageAutomationScore { get; init; }
    public double AverageResolutionHours { get; init; }
    public int CriticalCount { get; init; }
    public int ReopenedCount { get; init; }
    public string DominantRca { get; init; } = string.Empty;
    public string Color { get; init; } = "#2563EB";
}

public class ClusterNode
{
    public int Id { get; init; }
    public string Label { get; init; } = string.Empty;
    public int Group { get; init; }
    public double Size { get; init; }
    public double Score { get; init; }
    public string Category { get; init; } = string.Empty;
    public string Kind { get; init; } = "incident";
    public string Color { get; init; } = "#2563EB";
    public string IncidentNumber { get; init; } = string.Empty;
}

public class ClusterLink
{
    public int Source { get; init; }
    public int Target { get; init; }
    public double Value { get; init; }
    public string Kind { get; init; } = "similarity";
}

public class ClusterGraphDto
{
    public IReadOnlyList<ClusterDto> Clusters { get; init; } = Array.Empty<ClusterDto>();
    public IReadOnlyList<ClusterNode> Nodes { get; init; } = Array.Empty<ClusterNode>();
    public IReadOnlyList<ClusterLink> Links { get; init; } = Array.Empty<ClusterLink>();
}
