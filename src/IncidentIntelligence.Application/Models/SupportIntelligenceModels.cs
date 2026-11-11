using System.ComponentModel.DataAnnotations;

namespace IncidentIntelligence.Application.Models;

/// <summary>Aggregated metrics for the GPv2 support intelligence dashboard.</summary>
public sealed record SupportDashboardDto(
    int TotalIncidents,
    int TotalModulesCovered,
    int RcaPatternCount,
    int AutomationOpportunityCount,
    int KnowledgeAssetCount,
    double KnowledgeCoveragePercent,
    int ModulesCompleted,
    int KnownGapCount,
    string TopRca,
    string TopResolutionType,
    string TopBusinessCategory,
    string TopAutomationCandidate,
    IReadOnlyList<SupportCountPointDto> IncidentsByModule,
    IReadOnlyList<SupportCountPointDto> IncidentsByBusinessCategory,
    IReadOnlyList<SupportCountPointDto> IncidentsByResolutionCategory,
    IReadOnlyList<SupportRcaHeatmapRowDto> RcaHeatmap,
    IReadOnlyList<SupportMonthlyPointDto> TopRcaTrend,
    IReadOnlyList<SupportMonthlyPointDto> MonthlyIncidentTrend,
    DateTimeOffset GeneratedAt);

/// <summary>A label and incident count used by dashboard charts.</summary>
public sealed record SupportCountPointDto(string Label, int Count);

/// <summary>Incident count for a calendar month.</summary>
public sealed record SupportMonthlyPointDto(string Month, int Count);

/// <summary>RCA counts by support module for the dashboard heat map.</summary>
public sealed record SupportRcaHeatmapRowDto(string Pattern, int Total, IReadOnlyDictionary<string, int> ModuleCounts);

/// <summary>Data-derived summary for one support module.</summary>
public sealed record SupportModuleDto(
    string Module,
    int IncidentCount,
    int RcaPatternCount,
    int AutomationOpportunityCount,
    int KnowledgeAssetCount,
    string TopRca,
    string TopResolution,
    string CommonIssuePattern,
    IReadOnlyList<string> KnownDependencies,
    IReadOnlyList<string> AutomationOpportunities);

/// <summary>A candidate automation inferred from recurring incident data.</summary>
public sealed record SupportAutomationDto(
    string Module,
    string RecurringIssue,
    int IncidentCount,
    string CommonRca,
    string CurrentSupportActivity,
    string SuggestedAutomation,
    string BusinessImpact,
    string Priority,
    string Status,
    string EvidenceBasis);

/// <summary>A recurring label and its count and observed direction.</summary>
public sealed record SupportTrendDto(string Label, int Occurrences, string Trend);

/// <summary>Filtered issue, RCA, resolution, and customer-problem summaries.</summary>
public sealed record SupportIncidentInsightsDto(
    IReadOnlyList<SupportTrendDto> TopIssues,
    IReadOnlyList<SupportTrendDto> TopRca,
    IReadOnlyList<SupportTrendDto> TopResolutions,
    IReadOnlyList<SupportTrendDto> TopCustomerProblems,
    IReadOnlyList<string> Modules,
    IReadOnlyList<string> BusinessCategories,
    IReadOnlyList<string> ResolutionCategories);

/// <summary>Curated architecture and support knowledge for one module.</summary>
public sealed record SupportKnowledgeDto(
    string Module,
    string Purpose,
    string ArchitectureSummary,
    IReadOnlyList<string> SystemsInvolved,
    IReadOnlyList<string> Dependencies,
    IReadOnlyList<string> BusinessFunctions,
    IReadOnlyList<string> SourceOfRecord,
    IReadOnlyList<string> UserLifecycleFlow,
    IReadOnlyList<string> RolePermissionFlow,
    IReadOnlyList<string> DocumentedIncidentPatterns,
    IReadOnlyList<string> DocumentedRcaPatterns,
    IReadOnlyList<string> KnownGaps,
    IReadOnlyList<string> CommonIncidents,
    IReadOnlyList<string> CommonRca,
    IReadOnlyList<string> KnownChecks,
    IReadOnlyList<SupportKnowledgeAutomationDto> AutomationIdeas,
    string ExecutiveSummary,
    IReadOnlyList<SupportKnowledgeSectionDto> Sections);

/// <summary>A searchable knowledge repository section with documentation status.</summary>
public sealed record SupportKnowledgeSectionDto(
    string Key,
    string Title,
    string Status,
    int DisplayOrder,
    IReadOnlyList<SupportKnowledgeItemDto> Items);

/// <summary>A knowledge item that can be used as an evidence-backed support reference.</summary>
public sealed record SupportKnowledgeItemDto(
    string Title,
    string Description,
    string BusinessValue,
    int DisplayOrder);

/// <summary>A curated automation idea with its description and intended business value.</summary>
public sealed record SupportKnowledgeAutomationDto(string Title, string Description, string BusinessValue);

/// <summary>Support troubleshooting checks grouped by L1 and L2 responsibility.</summary>
public sealed record SupportChecklistDto(
    string Module,
    IReadOnlyList<string> L1Checks,
    IReadOnlyList<string> L2Checks);

/// <summary>Issue description submitted for evidence-based support investigation guidance.</summary>
public sealed record SupportInvestigationRequest
{
    [Required, MaxLength(2000)]
    public required string Description { get; init; }
}

/// <summary>Historical incident evidence and support guidance related to an issue description.</summary>
public sealed record SupportInvestigationDto(
    string RelatedModule,
    string ModuleConfidence,
    IReadOnlyList<SupportInvestigationThemeDto> SimilarIncidentThemes,
    IReadOnlyList<SupportTrendDto> FrequentRcaPatterns,
    IReadOnlyList<SupportTrendDto> FrequentResolutionPatterns,
    IReadOnlyList<string> RecommendedL1Checks,
    IReadOnlyList<string> RecommendedL2Checks,
    IReadOnlyList<SupportInvestigationReferenceDto> RelatedRunbooks,
    IReadOnlyList<SupportInvestigationReferenceDto> RelatedKnowledge,
    IReadOnlyList<SupportInvestigationReferenceDto> KnownGaps,
    IReadOnlyList<SupportInvestigationReferenceDto> AutomationOpportunities);

/// <summary>A historical incident theme and examples that share terms with the submitted issue.</summary>
public sealed record SupportInvestigationThemeDto(
    string Theme,
    int Occurrences,
    IReadOnlyList<string> ExampleIncidents);

/// <summary>A runbook, knowledge item, gap, or automation reference returned for investigation.</summary>
public sealed record SupportInvestigationReferenceDto(
    string Title,
    string Description,
    string Status);