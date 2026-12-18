namespace IncidentIntelligence.Application.Models;

/// <summary>
/// A guided operational playbook. Each playbook is an investigation workflow an operator
/// follows for a class of issue. The source document (number, status, author, version) is
/// intentionally not modelled here: operators navigate workflows, not documents.
/// </summary>
public sealed record InvestigationPlaybookDto(
    string Key,
    string Title,
    string Kind,
    string Domain,
    string EscalationTeam,
    IReadOnlyList<string> InvestigationFlow,
    IReadOnlyList<string> CommonOutcomes,
    IReadOnlyList<string> TechnicalValidation);

/// <summary>Read-only knowledge article details and guided-investigation availability.</summary>
public sealed record KnowledgeArticleDetailsDto(
    string Number,
    string Version,
    string Title,
    string WorkflowStatus,
    string Category,
    string Author,
    string LastUpdated,
    string Content,
    bool HasGuidedInvestigation,
    string? GuidedInvestigationTitle,
    string? GuidedInvestigationUnavailableReason);

/// <summary>Resolved article details and the exact playbook key, when actionable.</summary>
public sealed record KnowledgeArticleLookup(
    KnowledgeArticleDetailsDto Article,
    string? PlaybookKey);
