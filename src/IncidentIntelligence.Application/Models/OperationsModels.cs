using System.ComponentModel.DataAnnotations;

namespace IncidentIntelligence.Application.Models;

/// <summary>A client-safe label and aggregated count.</summary>
public sealed record OperationsCountDto(string Label, int Count);

/// <summary>Aggregated incident volume for one calendar month.</summary>
public sealed record OperationsTrendPointDto(string Period, int Total);

/// <summary>
/// An aggregated incident theme. Themes never contain ticket numbers, customer details,
/// raw notes or a per-ticket root cause.
/// </summary>
public sealed record OperationsThemeDto(
    string Key,
    string Title,
    string Module,
    string ModuleKey,
    string Category,
    int Occurrences,
    string Trend,
    string EscalationTeam,
    string ResolutionCategory,
    IReadOnlyList<string> InvestigationAreas);

/// <summary>Top-level measures for the operations dashboard.</summary>
public sealed record OperationsDashboardDto(
    int IncidentsAnalysed,
    int ModulesCovered,
    int RecurringThemes,
    int AutomationCandidates,
    int EscalationTeams,
    double P1Readiness,
    IReadOnlyList<OperationsCountDto> TopModules,
    IReadOnlyList<OperationsCountDto> TopCategories,
    IReadOnlyList<OperationsCountDto> ResolutionMix,
    IReadOnlyList<OperationsTrendPointDto> IncidentTrend,
    IReadOnlyList<OperationsThemeDto> TopThemes,
    DateTimeOffset GeneratedAt);

/// <summary>Client-safe card for one operational module.</summary>
public sealed record OperationsModuleCardDto(
    string Key,
    string Name,
    string Purpose,
    int IncidentCount,
    int ThemeCount,
    int ManualActivityCount,
    int AutomationCandidateCount,
    double P1Readiness,
    string EscalationTeam,
    IReadOnlyList<string> Dependencies,
    IReadOnlyList<string> InvestigationPlaybooks);

/// <summary>Paged, filtered theme explorer result.</summary>
public sealed record OperationsThemeExplorerDto(
    IReadOnlyList<OperationsThemeDto> Items,
    int Total,
    IReadOnlyList<string> Modules,
    IReadOnlyList<string> Categories,
    IReadOnlyList<string> Trends,
    DateTimeOffset GeneratedAt);

/// <summary>A runbook, checklist, gap or knowledge reference.</summary>
public sealed record OperationsReferenceDto(string Title, string Description, string Status);

/// <summary>One recurring manual support activity and its automation opportunity.</summary>
public sealed record OperationsAutomationOpportunityDto(
    string Key,
    string Module,
    string ModuleKey,
    string CurrentActivity,
    string CurrentManualEffort,
    string EstimatedReducedEffort,
    string PotentialTimeSaved,
    string SupportImpact,
    int Occurrences,
    string SuggestedOpportunity,
    string ExpectedBenefit,
    string Priority,
    string Readiness,
    string EvidenceBasis);

/// <summary>Operations Intelligence view built from aggregated incident patterns.</summary>
public sealed record OperationsIntelligenceDto(
    IReadOnlyList<OperationsCountDto> TopIncidentCategories,
    IReadOnlyList<OperationsThemeDto> TopRepeatedInvestigations,
    IReadOnlyList<OperationsCountDto> TopEscalationPaths,
    IReadOnlyList<OperationsAutomationOpportunityDto> TopManualActivities,
    IReadOnlyList<OperationsCountDto> TopResolutionCategories,
    IReadOnlyList<OperationsTrendPointDto> IncidentTrends,
    IReadOnlyList<OperationsCountDto> InvestigationAreaMix,
    DateTimeOffset GeneratedAt);

/// <summary>Automation discovery portfolio of repeated support activities.</summary>
public sealed record AutomationDiscoveryDto(
    IReadOnlyList<OperationsAutomationOpportunityDto> Opportunities,
    int TotalActivities,
    int TotalOccurrences,
    int HighPriorityCount,
    IReadOnlyList<OperationsCountDto> ByModule,
    DateTimeOffset GeneratedAt);

/// <summary>P1 preparation view for one module.</summary>
public sealed record P1ModuleDto(
    string Key,
    string Name,
    string EscalationTeam,
    int IncidentCount,
    double P1Readiness,
    IReadOnlyList<string> Dependencies,
    IReadOnlyList<string> MonitoringSources,
    IReadOnlyList<string> Runbooks,
    IReadOnlyList<OperationsThemeDto> PreviousSimilarIncidentThemes,
    IReadOnlyList<string> CommonFailureAreas,
    IReadOnlyList<string> StandardInvestigationFlow);

/// <summary>P1 Command Center payload.</summary>
public sealed record P1CommandCenterDto(
    IReadOnlyList<P1ModuleDto> Modules,
    int ModulesCovered,
    double AverageReadiness,
    string Notice,
    DateTimeOffset GeneratedAt);

/// <summary>Client-safe knowledge for one module. Architecture detail is intentionally excluded.</summary>
public sealed record KnowledgeModuleDto(
    string Key,
    string Name,
    IReadOnlyList<string> L1Checks,
    IReadOnlyList<string> L2Checks,
    IReadOnlyList<string> OperationalLearnings,
    IReadOnlyList<string> MonitoringInformation,
    IReadOnlyList<string> Runbooks,
    IReadOnlyList<string> ValidationProcesses,
    IReadOnlyList<string> KnownGaps);

/// <summary>Knowledge Hub payload.</summary>
public sealed record KnowledgeHubDto(
    IReadOnlyList<KnowledgeModuleDto> Modules,
    DateTimeOffset GeneratedAt);

/// <summary>Overview section of a module detail page.</summary>
public sealed record ModuleOverviewDto(
    string Purpose,
    string SystemContext,
    IReadOnlyList<string> Dependencies,
    IReadOnlyList<string> BusinessFunctions);

/// <summary>Operations section of a module detail page.</summary>
public sealed record ModuleOperationsDto(
    IReadOnlyList<OperationsReferenceDto> Monitoring,
    IReadOnlyList<OperationsReferenceDto> Dashboards,
    IReadOnlyList<OperationsReferenceDto> Alerts,
    IReadOnlyList<OperationsReferenceDto> Reports,
    IReadOnlyList<OperationsReferenceDto> Runbooks);

/// <summary>Support knowledge section of a module detail page.</summary>
public sealed record ModuleSupportKnowledgeDto(
    IReadOnlyList<OperationsThemeDto> CommonIncidentTypes,
    IReadOnlyList<string> L1Checks,
    IReadOnlyList<string> L2Checks,
    IReadOnlyList<string> KnownGaps,
    IReadOnlyList<string> LessonsLearned,
    IReadOnlyList<string> ValidationProcesses);

/// <summary>Incident intelligence section of a module detail page.</summary>
public sealed record ModuleIncidentIntelligenceDto(
    IReadOnlyList<OperationsCountDto> FrequentRcaCategories,
    IReadOnlyList<OperationsCountDto> FrequentResolutionCategories,
    IReadOnlyList<OperationsThemeDto> SimilarIncidentThemes,
    IReadOnlyList<OperationsTrendPointDto> Trends);

/// <summary>Automation section of a module detail page.</summary>
public sealed record ModuleAutomationDto(
    IReadOnlyList<OperationsAutomationOpportunityDto> ManualActivities,
    IReadOnlyList<OperationsThemeDto> RepeatedInvestigations,
    IReadOnlyList<OperationsAutomationOpportunityDto> Opportunities);

/// <summary>Full module detail payload with the five required tabs.</summary>
public sealed record OperationsModuleDetailDto(
    OperationsModuleCardDto Summary,
    ModuleOverviewDto Overview,
    ModuleOperationsDto Operations,
    ModuleSupportKnowledgeDto SupportKnowledge,
    ModuleIncidentIntelligenceDto IncidentIntelligence,
    ModuleAutomationDto Automation);

/// <summary>Free-text issue description submitted for investigation guidance.</summary>
public sealed record OperationsTriageRequest
{
    [Required, MaxLength(2000)]
    public required string Description { get; init; }

    [MaxLength(120)]
    public string? ModuleKey { get; init; }
}

/// <summary>Quick-select entry point for the most common support issues.</summary>
public sealed record OperationsQuickSelectDto(
    string ModuleKey,
    string Label,
    int IncidentCount,
    string TopInvestigationArea,
    string TopResolutionCategory,
    IReadOnlyList<string> CommonInvestigationAreas);

/// <summary>One actionable step in the recommended investigation path.</summary>
public sealed record OperationsInvestigationStepDto(
    int Step,
    string Phase,
    string Title,
    string Detail,
    string Purpose,
    string ExpectedResult,
    string IfFailed,
    string IfPassed);

/// <summary>Optional supporting evidence hidden from the primary investigation flow.</summary>
public sealed record OperationsTechnicalEvidenceDto(string Title, string Content, string Format);

/// <summary>Optional screenshot that supports a specific UI or error validation.</summary>
public sealed record OperationsScreenshotDto(string Title, string Url, string AltText);

/// <summary>
/// Investigation guidance only. Deliberately contains no RCA, no incident numbers and
/// no customer or ticket content.
/// </summary>
public sealed record OperationsTriageDto(
    string IssueType,
    string IssueSummary,
    IReadOnlyList<string> Symptoms,
    string RelatedModule,
    string ModuleKey,
    string Confidence,
    int IncidentVolume,
    string InvestigationDifficulty,
    string GuidanceNotice,
    IReadOnlyList<OperationsInvestigationStepDto> InvestigationPath,
    IReadOnlyList<OperationsCountDto> MostCommonOutcomes,
    string EscalationTeam,
    string EscalationCondition,
    string ExpectedOutcome,
    IReadOnlyList<OperationsCountDto> CommonResolutionCategories,
    IReadOnlyList<OperationsThemeDto> SimilarIncidentThemes,
    IReadOnlyList<OperationsAutomationOpportunityDto> RelatedAutomationOpportunities,
    IReadOnlyList<OperationsTechnicalEvidenceDto> TechnicalEvidence,
    IReadOnlyList<OperationsScreenshotDto> Screenshots);
