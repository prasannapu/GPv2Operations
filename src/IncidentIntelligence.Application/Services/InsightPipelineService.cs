using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Application.Analysis;
using IncidentIntelligence.Application.Models;

namespace IncidentIntelligence.Application.Services;

/// <summary>
/// Exposes the transparent analysis pipeline (how rows become insight) and the on-demand
/// leadership read-out used for the executive demo moment.
/// </summary>
public class InsightPipelineService : IInsightPipelineService
{
    private readonly IIncidentRepository _repository;
    private readonly IAnalysisCache _analysis;

    public InsightPipelineService(IIncidentRepository repository, IAnalysisCache analysis)
    {
        _repository = repository;
        _analysis = analysis;
    }

    public async Task<InsightPipelineDto> GetPipelineAsync(CancellationToken cancellationToken = default)
    {
        var incidents = await _repository.GetAllAsync(cancellationToken);
        var result = _analysis.Get(incidents);
        var source = incidents.Count == 0 ? "No data" : "Imported ServiceNow history";
        return IncidentAnalysisEngine.BuildPipeline(incidents, result, source);
    }

    public async Task<LeadershipSummaryDto> GetLeadershipSummaryAsync(CancellationToken cancellationToken = default)
    {
        var incidents = await _repository.GetAllAsync(cancellationToken);
        var result = _analysis.Get(incidents);
        var portfolio = AutomationDiscoveryService.Build(incidents, result);
        return IncidentAnalysisEngine.BuildLeadershipSummary(incidents, result, portfolio);
    }
}
