using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Application.Models;
using Microsoft.AspNetCore.Mvc;

namespace IncidentIntelligence.Api.Controllers;

[ApiController]
[Route("api/operations")]
public sealed class OperationsController(
    IOperationsIntelligenceService operations,
    IInvestigationPlaybookLibrary playbooks) : ControllerBase
{
    [HttpGet("dashboard")]
    public Task<OperationsDashboardDto> Dashboard(CancellationToken cancellationToken)
        => operations.GetDashboardAsync(cancellationToken);

    [HttpGet("modules")]
    public Task<IReadOnlyList<OperationsModuleCardDto>> Modules(CancellationToken cancellationToken)
        => operations.GetModulesAsync(cancellationToken);

    [HttpGet("modules/{key}")]
    public async Task<ActionResult<OperationsModuleDetailDto>> Module(string key, CancellationToken cancellationToken)
    {
        var module = await operations.GetModuleAsync(key, cancellationToken);
        return module is null ? NotFound() : Ok(module);
    }

    [HttpGet("themes")]
    public Task<OperationsThemeExplorerDto> Themes(
        [FromQuery] string? module,
        [FromQuery] string? category,
        [FromQuery] string? trend,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
        => operations.GetThemesAsync(module, category, trend, search, page, pageSize, cancellationToken);

    [HttpGet("intelligence")]
    public Task<OperationsIntelligenceDto> Intelligence(CancellationToken cancellationToken)
        => operations.GetOperationsAsync(cancellationToken);

    [HttpGet("automation")]
    public Task<AutomationDiscoveryDto> Automation(CancellationToken cancellationToken)
        => operations.GetAutomationAsync(cancellationToken);

    [HttpGet("p1")]
    public Task<P1CommandCenterDto> P1([FromQuery] string? module, CancellationToken cancellationToken)
        => operations.GetP1CommandCenterAsync(module, cancellationToken);

    [HttpGet("triage/quick-select")]
    public Task<IReadOnlyList<OperationsQuickSelectDto>> TriageQuickSelect(CancellationToken cancellationToken)
        => operations.GetTriageQuickSelectAsync(cancellationToken);

    [HttpGet("triage/suggestions")]
    public IReadOnlyList<string> TriageSuggestions()
        => playbooks.GetSuggestedIssues();

    [HttpPost("triage")]
    public async Task<ActionResult<OperationsTriageDto>> Triage(
        [FromBody] OperationsTriageRequest request,
        CancellationToken cancellationToken)
    {
        var description = request.Description?.Trim() ?? string.Empty;
        if (description.Length < 3)
            return BadRequest("Describe the issue in at least 3 characters.");

        return Ok(await operations.TriageAsync(description, request.ModuleKey, cancellationToken));
    }
}
