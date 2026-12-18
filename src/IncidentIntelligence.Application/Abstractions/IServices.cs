using IncidentIntelligence.Application.Common;
using IncidentIntelligence.Application.Models;
using IncidentIntelligence.Domain.Entities;

namespace IncidentIntelligence.Application.Abstractions;

public interface IDashboardService
{
    Task<DashboardSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default);
}

public interface IIncidentQueryService
{
    Task<PagedResult<IncidentListItemDto>> SearchAsync(IncidentQuery query, CancellationToken cancellationToken = default);
    Task<IncidentDetailDto?> GetDetailAsync(int id, CancellationToken cancellationToken = default);
    Task<IncidentFilterOptionsDto> GetFilterOptionsAsync(CancellationToken cancellationToken = default);
}

public interface IAutomationDiscoveryService
{
    Task<AutomationPortfolioDto> GetPortfolioAsync(CancellationToken cancellationToken = default);
}

public interface IClusteringService
{
    Task<ClusterGraphDto> GetClusterGraphAsync(CancellationToken cancellationToken = default);
}

public interface IExecutiveInsightsService
{
    Task<ExecutiveInsightsDto> GetInsightsAsync(CancellationToken cancellationToken = default);
}

public interface ISupportIntelligenceService
{
    Task<SupportDashboardDto> GetDashboardAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SupportModuleDto>> GetModulesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SupportAutomationDto>> GetAutomationAsync(CancellationToken cancellationToken = default);
    Task<SupportIncidentInsightsDto> GetIncidentInsightsAsync(
        string? module,
        DateTimeOffset? from,
        DateTimeOffset? to,
        string? businessCategory,
        string? resolutionCategory,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SupportKnowledgeDto>> GetKnowledgeAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SupportChecklistDto>> GetChecklistsAsync(CancellationToken cancellationToken = default);
    Task<SupportInvestigationDto> InvestigateAsync(string description, CancellationToken cancellationToken = default);
}

public interface IOperationsIntelligenceService
{
    Task<OperationsDashboardDto> GetDashboardAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OperationsModuleCardDto>> GetModulesAsync(CancellationToken cancellationToken = default);
    Task<OperationsModuleDetailDto?> GetModuleAsync(string key, CancellationToken cancellationToken = default);
    Task<OperationsThemeExplorerDto> GetThemesAsync(
        string? module,
        string? category,
        string? trend,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<OperationsIntelligenceDto> GetOperationsAsync(CancellationToken cancellationToken = default);
    Task<AutomationDiscoveryDto> GetAutomationAsync(CancellationToken cancellationToken = default);
    Task<P1CommandCenterDto> GetP1CommandCenterAsync(string? module, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OperationsQuickSelectDto>> GetTriageQuickSelectAsync(CancellationToken cancellationToken = default);
    Task<OperationsTriageDto> TriageAsync(string description, string? moduleKey = null, CancellationToken cancellationToken = default);
    Task<OperationsTriageDto> TriageWithPlaybookAsync(
        string description,
        string playbookKey,
        CancellationToken cancellationToken = default);
}

public interface ICopilotService
{
    Task<CopilotResponseDto> AskAsync(CopilotRequest request, CancellationToken cancellationToken = default);
}

public interface ICopilotChatService
{
    Task<CopilotChatResponse> AskAsync(CopilotChatRequest request, CancellationToken cancellationToken = default);
    IAsyncEnumerable<CopilotChatStreamEvent> StreamAsync(
        CopilotChatRequest request,
        CancellationToken cancellationToken = default);
}

public interface IInsightPipelineService
{
    Task<InsightPipelineDto> GetPipelineAsync(CancellationToken cancellationToken = default);
    Task<LeadershipSummaryDto> GetLeadershipSummaryAsync(CancellationToken cancellationToken = default);
}

/// <summary>Reads a ServiceNow export (CSV or Excel) into domain incidents.</summary>
public interface IIncidentFileReader
{
    bool CanRead(string fileName);
    Task<IReadOnlyList<Incident>> ReadAsync(Stream stream, string fileName, CancellationToken cancellationToken = default);
}

/// <summary>Owns the loaded dataset: provenance, auto-load at startup and manual import.</summary>
public interface IDatasetService
{
    Task<DatasetStatusDto> GetStatusAsync(CancellationToken cancellationToken = default);
    Task<DatasetStatusDto> ImportAsync(Stream stream, string fileName, CancellationToken cancellationToken = default);
    Task<DatasetStatusDto> EnsureLoadedAsync(CancellationToken cancellationToken = default);
}

/// <summary>Configuration for the dataset the API auto-loads on startup.</summary>
public class DatasetOptions
{
    public string? SeedFilePath { get; set; }

    public bool EnableCsvSeed { get; set; } = true;
}

/// <summary>
/// Hidden, in-memory library of investigation playbooks derived from the bundled support
/// knowledge source. Powers free-text investigation matching inside triage; it is never
/// exposed as a browsable catalogue.
/// </summary>
public interface IInvestigationPlaybookLibrary
{
    IReadOnlyList<InvestigationPlaybookDto> All { get; }

    IReadOnlyList<KnowledgeArticle> GetArticlesByNumber(string number);

    IReadOnlyList<string> GetSuggestedIssues(int limit = 5);

    IReadOnlyList<InvestigationPlaybookDto> Search(string description, string? moduleName = null, int limit = 5);

    InvestigationPlaybookDto? FindGuidedPlaybook(string key);
}

public interface IKnowledgeArticleService
{
    Task<KnowledgeArticleLookup?> GetByReferenceAsync(
        string number,
        string? version,
        CancellationToken cancellationToken = default);
}

public interface IInvestigationPlaybookLibraryInitializer
{
    int InitializeFromJson(string? filePath);

    int InitializeFromPostgres(IReadOnlyList<KnowledgeArticle> articles);
}

public interface IInvestigationPlaybookSourceInitializer
{
    Task InitializeAsync(CancellationToken cancellationToken = default);
}

/// <summary>Configuration for the bundled investigation playbook library.</summary>
public class PlaybookLibraryOptions
{
    public string Source { get; set; } = "Json";

    public string? FilePath { get; set; }
}
