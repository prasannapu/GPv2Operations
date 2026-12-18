using System.Text.RegularExpressions;
using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Application.Analysis;
using IncidentIntelligence.Application.Models;
using IncidentIntelligence.Domain.Catalog;
using IncidentIntelligence.Domain.Entities;

namespace IncidentIntelligence.Application.Services;

/// <summary>
/// Produces client-safe operational intelligence from aggregated incident patterns.
/// Raw descriptions, work notes, customers, ticket numbers and per-ticket RCA never leave
/// this service; only curated module knowledge and aggregate counts are returned.
/// </summary>
public sealed class OperationsIntelligenceService : IOperationsIntelligenceService
{
    private const string GuidanceNotice =
        "Investigation guidance only. This view shows aggregated historical patterns and curated checks; " +
        "it does not determine or predict root cause.";

    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "about", "after", "again", "also", "because", "been", "before", "being", "between", "cannot",
        "could", "does", "during", "from", "have", "into", "issue", "issues", "more", "most", "other",
        "should", "some", "than", "that", "their", "them", "then", "there", "these", "they", "thing",
        "this", "through", "under", "using", "very", "when", "where", "which", "while", "with", "would",
        "unable", "please", "help", "need", "needs", "user", "users", "customer", "customers", "portal",
        "gpv2", "support", "ticket", "tickets", "incident", "incidents", "problem", "error", "issue"
    };

    private static readonly Dictionary<string, string> CategoryAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["User Management"] = "Roles & Permissions",
        ["Account Synchronization"] = "Account Migration & Onboarding",
        ["Access & Roles"] = "Roles & Permissions",
        ["Authentication"] = "Login & Authentication",
        ["Data Migration"] = "Account Migration & Onboarding",
        ["Integration & APIs"] = "Integration & API Errors",
        ["Reporting & Analytics"] = "Reporting & Notifications",
        ["Performance"] = "Performance & Availability",
        ["Sites & Locations"] = "Site & Location Visibility",
        ["Service Tickets"] = "Ticket & Case Visibility",
        ["Inventory"] = "Inventory & Space Data",
        ["Notifications"] = "Reporting & Notifications",
        ["Login & Authentication"] = "Login & Authentication"
    };

    private readonly IIncidentRepository _repository;
    private readonly ISupportKnowledgeRepository _supportKnowledgeRepository;
    private readonly IInvestigationPlaybookLibrary _playbooks;

    public OperationsIntelligenceService(
        IIncidentRepository repository,
        ISupportKnowledgeRepository supportKnowledgeRepository,
        IInvestigationPlaybookLibrary playbooks)
    {
        _repository = repository;
        _supportKnowledgeRepository = supportKnowledgeRepository;
        _playbooks = playbooks;
    }

    public async Task<OperationsDashboardDto> GetDashboardAsync(CancellationToken cancellationToken = default)
    {
        var snapshot = await BuildSnapshotAsync(cancellationToken);
        var observed = snapshot.Groups.Where(group => group.Incidents.Count > 0).ToList();
        var automation = observed.Where(group => !string.IsNullOrWhiteSpace(group.Theme.SuggestedOpportunity)).ToList();
        var coveredModules = snapshot.Modules.Where(module => module.IncidentCount > 0).ToList();

        return new OperationsDashboardDto(
            _playbooks.All.Count,
            snapshot.Incidents.Count,
            coveredModules.Count,
            observed.Count,
            automation.Count,
            coveredModules.Select(module => module.Module.EscalationTeam).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            Math.Round(coveredModules.Select(module => Readiness(module.Module)).DefaultIfEmpty(0).Average(), 0),
            TopModules(snapshot, 8),
            TopCategories(snapshot, 8),
            CountBy(snapshot.Incidents, incident => incident.ResolutionCategory, "Unclassified", 8),
            MonthlyTrend(snapshot.Incidents),
            observed.OrderByDescending(group => group.Incidents.Count).ThenBy(group => group.Theme.Title, StringComparer.OrdinalIgnoreCase)
                .Take(8).Select(group => group.ToDto()).ToArray(),
            DateTimeOffset.UtcNow);
    }

    public async Task<IReadOnlyList<OperationsModuleCardDto>> GetModulesAsync(CancellationToken cancellationToken = default)
    {
        var snapshot = await BuildSnapshotAsync(cancellationToken);
        return snapshot.Modules.Select(module => module.ToCard()).ToArray();
    }

    public async Task<OperationsModuleDetailDto?> GetModuleAsync(string key, CancellationToken cancellationToken = default)
    {
        var snapshot = await BuildSnapshotAsync(cancellationToken);
        var module = snapshot.Modules.FirstOrDefault(item =>
            string.Equals(item.Module.Key, key, StringComparison.OrdinalIgnoreCase)
            || string.Equals(item.Module.Name, key, StringComparison.OrdinalIgnoreCase));
        if (module is null) return null;

        var groups = snapshot.Groups
            .Where(group => group.Module.Key == module.Module.Key && group.Incidents.Count > 0)
            .OrderByDescending(group => group.Incidents.Count)
            .ThenBy(group => group.Theme.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var opportunities = groups.Select(group => group.ToOpportunity()).ToArray();

        return new OperationsModuleDetailDto(
            module.ToCard(),
            new ModuleOverviewDto(
                module.Module.Purpose,
                module.Module.SystemContext,
                module.Module.Dependencies,
                module.Module.Themes.Select(theme => theme.Title).ToArray()),
            new ModuleOperationsDto(
                References(module.Module.MonitoringSources, "Monitored", "Aggregated monitoring information only; confirm the live signal with the owning team."),
                References(module.Module.Dashboards, "Available"),
                References(module.Module.Alerts, "Active"),
                References(module.Module.Reports, "Available"),
                References(module.Module.Runbooks, "Documented")),
            new ModuleSupportKnowledgeDto(
                groups.Select(group => group.ToDto()).ToArray(),
                module.Module.L1Checks,
                module.Module.L2Checks,
                module.Module.KnownGaps,
                module.Module.LessonsLearned,
                module.Module.ValidationProcesses),
            new ModuleIncidentIntelligenceDto(
                CountBy(module.Incidents, incident => incident.RcaPattern, "Not classified", 8),
                CountBy(module.Incidents, incident => incident.ResolutionCategory, "Unclassified", 8),
                groups.Select(group => group.ToDto()).ToArray(),
                MonthlyTrend(module.Incidents)),
            new ModuleAutomationDto(opportunities, groups.Select(group => group.ToDto()).ToArray(), opportunities));
    }

    public async Task<OperationsThemeExplorerDto> GetThemesAsync(
        string? module,
        string? category,
        string? trend,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var snapshot = await BuildSnapshotAsync(cancellationToken);
        var query = search?.Trim().ToLowerInvariant() ?? string.Empty;
        var rows = snapshot.Groups.Where(group => group.Incidents.Count > 0);

        if (!string.IsNullOrWhiteSpace(module))
            rows = rows.Where(group =>
                string.Equals(group.Module.Key, module, StringComparison.OrdinalIgnoreCase)
                || string.Equals(group.Module.Name, module, StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(category))
            rows = rows.Where(group => string.Equals(group.Module.Category, category, StringComparison.OrdinalIgnoreCase));

        var items = rows.Select(group => group.ToDto()).ToList();

        if (!string.IsNullOrWhiteSpace(trend))
            items = items.Where(item => string.Equals(item.Trend, trend, StringComparison.OrdinalIgnoreCase)).ToList();

        if (query.Length > 0)
            items = items.Where(item =>
                new[] { item.Title, item.Module, item.Category, item.ResolutionCategory, item.EscalationTeam }
                    .Concat(item.InvestigationAreas)
                    .Any(value => value.Contains(query, StringComparison.OrdinalIgnoreCase))).ToList();

        items = items.OrderByDescending(item => item.Occurrences)
            .ThenBy(item => item.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var safePageSize = Math.Clamp(pageSize, 5, 100);
        var safePage = Math.Max(page, 1);
        var total = items.Count;
        var paged = items.Skip((safePage - 1) * safePageSize).Take(safePageSize).ToArray();

        return new OperationsThemeExplorerDto(
            paged,
            total,
            OperationsCatalog.Modules.Select(item => item.Name).ToArray(),
            OperationsCatalog.Modules.Select(item => item.Category).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            items.Select(item => item.Trend).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(value => value).ToArray(),
            DateTimeOffset.UtcNow);
    }

    public async Task<OperationsIntelligenceDto> GetOperationsAsync(CancellationToken cancellationToken = default)
    {
        var snapshot = await BuildSnapshotAsync(cancellationToken);
        var observed = snapshot.Groups.Where(group => group.Incidents.Count > 0).ToList();

        var escalation = snapshot.Modules
            .Where(module => module.IncidentCount > 0)
            .GroupBy(module => module.Module.EscalationTeam, StringComparer.OrdinalIgnoreCase)
            .Select(group => new OperationsCountDto(group.Key, group.Sum(module => module.IncidentCount)))
            .OrderByDescending(item => item.Count)
            .ThenBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
            .Take(10)
            .ToArray();

        var investigationAreas = observed
            .SelectMany(group => group.Theme.InvestigationAreas.Select(area => new { Area = area, Count = group.Incidents.Count }))
            .GroupBy(item => item.Area, StringComparer.OrdinalIgnoreCase)
            .Select(group => new OperationsCountDto(group.Key, group.Sum(item => item.Count)))
            .OrderByDescending(item => item.Count)
            .ThenBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
            .Take(10)
            .ToArray();

        return new OperationsIntelligenceDto(
            TopModules(snapshot, 10),
            observed.OrderByDescending(group => group.Incidents.Count)
                .ThenBy(group => group.Theme.Title, StringComparer.OrdinalIgnoreCase)
                .Take(10).Select(group => group.ToDto()).ToArray(),
            escalation,
            observed.OrderByDescending(group => group.Incidents.Count)
                .ThenBy(group => group.Theme.Title, StringComparer.OrdinalIgnoreCase)
                .Take(10).Select(group => group.ToOpportunity()).ToArray(),
            CountBy(snapshot.Incidents, incident => incident.ResolutionCategory, "Unclassified", 10),
            MonthlyTrend(snapshot.Incidents),
            investigationAreas,
            DateTimeOffset.UtcNow);
    }

    public async Task<AutomationDiscoveryDto> GetAutomationAsync(CancellationToken cancellationToken = default)
    {
        var snapshot = await BuildSnapshotAsync(cancellationToken);
        var opportunities = snapshot.Groups
            .Where(group => group.Incidents.Count > 0 && !string.IsNullOrWhiteSpace(group.Theme.SuggestedOpportunity))
            .OrderByDescending(group => group.Incidents.Count)
            .ThenBy(group => group.Theme.Title, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.ToOpportunity())
            .ToArray();

        var byModule = opportunities
            .GroupBy(item => item.Module, StringComparer.OrdinalIgnoreCase)
            .Select(group => new OperationsCountDto(group.Key, group.Sum(item => item.Occurrences)))
            .OrderByDescending(item => item.Count)
            .ThenBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return new AutomationDiscoveryDto(
            opportunities,
            opportunities.Length,
            opportunities.Sum(item => item.Occurrences),
            opportunities.Count(item => item.Priority == "High"),
            byModule,
            DateTimeOffset.UtcNow);
    }

    public async Task<P1CommandCenterDto> GetP1CommandCenterAsync(string? module, CancellationToken cancellationToken = default)
    {
        var snapshot = await BuildSnapshotAsync(cancellationToken);
        var modules = snapshot.Modules
            .Where(item => string.IsNullOrWhiteSpace(module)
                || string.Equals(item.Module.Key, module, StringComparison.OrdinalIgnoreCase)
                || string.Equals(item.Module.Name, module, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(item => item.IncidentCount)
            .Select(item => new P1ModuleDto(
                item.Module.Key,
                item.Module.Name,
                item.Module.EscalationTeam,
                item.IncidentCount,
                Readiness(item.Module),
                item.Module.Dependencies,
                item.Module.MonitoringSources,
                item.Module.Runbooks,
                snapshot.Groups.Where(group => group.Module.Key == item.Module.Key && group.Incidents.Count > 0)
                    .OrderByDescending(group => group.Incidents.Count)
                    .Take(5).Select(group => group.ToDto()).ToArray(),
                item.Module.CommonFailureAreas,
                item.Module.InvestigationFlow))
            .ToArray();

        return new P1CommandCenterDto(
            modules,
            modules.Length,
            modules.Length == 0 ? 0 : Math.Round(modules.Average(item => item.P1Readiness), 0),
            "Use this view to prepare for a major incident. It shows aggregated themes, dependencies, monitoring sources and standard checks only; it is not a live incident record.",
            DateTimeOffset.UtcNow);
    }

    private static readonly (string Label, string ModuleKey)[] QuickSelectPicks =
    [
        ("User Management", "roles-permissions"),
        ("Service Tickets", "ticket-case-visibility"),
        ("Login Issues", "login-authentication"),
        ("Migration Issues", "account-migration"),
        ("Location Visibility", "site-location"),
        ("Cross Connect Issues", "inventory-space"),
        ("Notifications", "reporting-notifications")
    ];

    public async Task<IReadOnlyList<OperationsQuickSelectDto>> GetTriageQuickSelectAsync(
        CancellationToken cancellationToken = default)
    {
        var snapshot = await BuildSnapshotAsync(cancellationToken);

        return QuickSelectPicks.Select(pick =>
        {
            var module = snapshot.Modules.FirstOrDefault(item =>
                string.Equals(item.Module.Key, pick.ModuleKey, StringComparison.OrdinalIgnoreCase))
                ?? snapshot.Modules.First(item => item.Module.Key == "general-support");
            var groups = snapshot.Groups.Where(group =>
                group.Module.Key == module.Module.Key && group.Incidents.Count > 0).ToList();
            var areas = TopBusinessAreas(groups, 3).Select(item => item.Label).ToArray();
            var topResolution = groups
                .GroupBy(group => group.Theme.ResolutionCategory, StringComparer.OrdinalIgnoreCase)
                .Select(group => new OperationsCountDto(group.Key, group.Sum(item => item.Incidents.Count)))
                .OrderByDescending(item => item.Count)
                .ThenBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault()?.Label;

            return new OperationsQuickSelectDto(
                module.Module.Key,
                pick.Label,
                module.IncidentCount,
                areas.FirstOrDefault() ?? "User Records",
                string.IsNullOrWhiteSpace(topResolution) ? "Manual Fix" : topResolution,
                areas.Length > 0 ? areas : ["User Records", "Account Records"]);
        }).ToArray();
    }

    public Task<OperationsTriageDto> TriageAsync(
        string description,
        string? moduleKey = null,
        CancellationToken cancellationToken = default)
        => TriageCoreAsync(description, moduleKey, null, cancellationToken);

    public Task<OperationsTriageDto> TriageWithPlaybookAsync(
        string description,
        string playbookKey,
        CancellationToken cancellationToken = default)
        => TriageCoreAsync(description, null, playbookKey, cancellationToken);

    private async Task<OperationsTriageDto> TriageCoreAsync(
        string description,
        string? moduleKey,
        string? selectedPlaybookKey,
        CancellationToken cancellationToken)
    {
        var snapshot = await BuildSnapshotAsync(cancellationToken);
        var supportKnowledge = await _supportKnowledgeRepository.GetAllAsync(cancellationToken);
        var terms = Terms(description);
        var lower = description.ToLowerInvariant();
        var playbook = InvestigationPlaybookCatalog.Find(description);
        var isMigrationApprovalSync = ContainsAny(lower, "approve additional charge", "additional charge")
                                      && ContainsAny(lower, "insite")
                                      && ContainsAny(lower, "remote hands", "remote hand", "migration", "migrat");

        var ranked = snapshot.Modules.Select(module =>
        {
            var moduleText = string.Join(' ', new[]
            {
                module.Module.Name,
                module.Module.Category,
                module.Module.Purpose,
                string.Join(' ', module.Module.Dependencies),
                string.Join(' ', module.Module.CommonFailureAreas),
                string.Join(' ', module.Module.L1Checks),
                string.Join(' ', module.Module.L2Checks),
                string.Join(' ', module.Module.Themes.SelectMany(theme =>
                    new[] { theme.Title, string.Join(' ', theme.Keywords), string.Join(' ', theme.InvestigationAreas) }))
            }).ToLowerInvariant();

            var termScore = terms.Count(term => moduleText.Contains(term, StringComparison.Ordinal));
            var phraseScore = module.Module.Themes
                .SelectMany(theme => theme.Keywords)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count(keyword => keyword.Length > 2 && lower.Contains(keyword, StringComparison.OrdinalIgnoreCase));

            var themeScores = module.Module.Themes.Select(theme =>
            {
                var keywordScore = theme.Keywords
                    .Where(keyword => lower.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                    .Sum(keyword => keyword.Length * keyword.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length);
                var areaText = $"{theme.Title} {string.Join(' ', theme.InvestigationAreas)}".ToLowerInvariant();
                var areaScore = terms.Count(term => areaText.Contains(term, StringComparison.Ordinal));
                return new { Theme = theme, Score = keywordScore + areaScore };
            }).OrderByDescending(item => item.Score).ToList();

            return new { Module = module, Score = termScore + (phraseScore * 3), ThemeScores = themeScores };
        }).OrderByDescending(item => item.Score).ToArray();

        var forced = moduleKey is null
            ? null
            : ranked.FirstOrDefault(item =>
                string.Equals(item.Module.Module.Key, moduleKey, StringComparison.OrdinalIgnoreCase)
                || string.Equals(item.Module.Module.Name, moduleKey, StringComparison.OrdinalIgnoreCase));
        var playbookModule = playbook is null
            ? null
            : ranked.FirstOrDefault(item =>
                string.Equals(item.Module.Module.Key, playbook.ModuleKey, StringComparison.OrdinalIgnoreCase));

        var best = forced
            ?? playbookModule
            ?? ranked.FirstOrDefault(item => item.Score > 0)
            ?? ranked.First(item => item.Module.Module.Key == "general-support");
        var relevantKnowledge = FindRelevantKnowledge(best.Module.Module, lower, supportKnowledge);
        var topThemeScore = best.ThemeScores.FirstOrDefault()?.Score ?? 0;
        var selectedThemes = topThemeScore > 0
            ? best.ThemeScores.Where(item => item.Score == topThemeScore).Select(item => item.Theme).ToList()
            : [];

        var groups = snapshot.Groups
            .Where(group => group.Module.Key == best.Module.Module.Key && group.Incidents.Count > 0)
            .OrderByDescending(group => selectedThemes.Contains(group.Theme) ? 1 : 0)
            .ThenByDescending(group => group.Incidents.Count)
            .ThenBy(group => group.Theme.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var similarThemeGroups = selectedThemes.Count > 0
            ? groups.Where(group => selectedThemes.Contains(group.Theme)).Take(4).ToList()
            : groups.Take(4).ToList();
        var similarThemes = similarThemeGroups.Select(group => group.ToDto()).ToArray();
        if (selectedThemes.Count > 0 && similarThemes.Length == 0 && relevantKnowledge is not null)
        {
            similarThemes = selectedThemes.Take(4).Select(theme => new OperationsThemeDto(
                theme.Key,
                theme.Title,
                best.Module.Module.Name,
                best.Module.Module.Key,
                best.Module.Module.Category,
                0,
                "KB documented",
                best.Module.Module.EscalationTeam,
                theme.ResolutionCategory,
                theme.InvestigationAreas)).ToArray();
        }

        var resolutionGroups = selectedThemes.Count > 0 ? similarThemeGroups : groups;
        var resolutionCategories = resolutionGroups
            .GroupBy(group => group.Theme.ResolutionCategory, StringComparer.OrdinalIgnoreCase)
            .Select(group => new OperationsCountDto(group.Key, group.Sum(item => item.Incidents.Count)))
            .OrderByDescending(item => item.Count)
            .ThenBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
            .Take(6)
            .ToArray();

        var confidence = forced is not null || playbook is not null
            ? "High"
            : best.Score >= 9 ? "High" : best.Score >= 3 ? "Moderate" : "Low";
        var issueType = playbook?.IssueType
                        ?? selectedThemes.FirstOrDefault()?.Title
                        ?? FindKnowledgeIssueType(relevantKnowledge, lower)
                        ?? $"{best.Module.Module.Name} issue";
        // Prefer the team named by the matched article; it owns this specific KB flow.
        var selectedPlaybook = selectedPlaybookKey is null
            ? null
            : _playbooks.FindGuidedPlaybook(selectedPlaybookKey);
        var relatedPlaybooks = selectedPlaybook is not null
            ? new[] { selectedPlaybook }
            : _playbooks.Search(description, best.Module.Module.Name, 1);
        var escalationTeam = relatedPlaybooks.FirstOrDefault()?.EscalationTeam
            ?? playbook?.EscalationTeam
            ?? (isMigrationApprovalSync
                ? "User Management / Integration / InSite owners"
                : best.Module.Module.EscalationTeam);
        // A triage result is one investigation, not a concatenation of several
        // vaguely related KBs. Search can still be used elsewhere for discovery.
        var curatedPath = playbook is not null && playbook.Steps.Count > 0
            ? playbook.Steps
            : BuildInvestigationPath(
                best.Module.Module, description, issueType, relevantKnowledge, supportKnowledge);
        var investigationPath = MergeInvestigationPath(
            curatedPath,
            relatedPlaybooks);
        var outcomes = resolutionCategories
            .Take(3)
            .Select(item => new OperationsCountDto(OutcomeLabel(item.Label), item.Count))
            .ToArray();
        var investigationDifficulty = InvestigationDifficulty(best.Module.Module, selectedThemes);

        return new OperationsTriageDto(
            issueType,
            playbook is not null
                ? $"{issueType}: follow the decision flow to verify the reported symptom, identify the failing condition, and confirm the outcome."
                : $"{issueType} affecting {(isMigrationApprovalSync ? "user authorization synchronization to InSite" : best.Module.Module.Name)}; follow the checks below to confirm scope and recovery.",
            playbook?.Symptoms ?? [],
            playbook is not null
                ? OperationsCatalog.Modules.First(module => module.Key == playbook.ModuleKey).Name
                : isMigrationApprovalSync ? "User Management / InSite authorization sync" : best.Module.Module.Name,
            playbook?.ModuleKey ?? best.Module.Module.Key,
            confidence,
            best.Module.IncidentCount,
            investigationDifficulty,
            GuidanceNotice,
            investigationPath,
            outcomes,
            escalationTeam,
            playbook?.EscalationCondition
                ?? "Escalate when a validation or synchronization handoff fails, the issue remains after confirmation, or impact is broad.",
            playbook?.ExpectedOutcome
                ?? "The original user-visible workflow succeeds and the expected source and destination state is confirmed.",
            resolutionCategories,
            similarThemes,
            similarThemeGroups.Select(group => group.ToOpportunity()).ToArray(),
            playbook?.TechnicalEvidence ?? [],
            playbook?.Screenshots ?? [],
            relatedPlaybooks);
    }

    private static OperationsInvestigationStepDto[] MergeInvestigationPath(
        IReadOnlyList<OperationsInvestigationStepDto> curatedPath,
        IReadOnlyList<InvestigationPlaybookDto> relatedPlaybooks)
    {
        if (relatedPlaybooks.Count == 0 || relatedPlaybooks.All(playbook => playbook.InvestigationFlow.Count == 0))
            return curatedPath.ToArray();

        if (relatedPlaybooks.Count == 1)
        {
            var playbook = relatedPlaybooks[0];
            var actionableFlow = playbook.InvestigationFlow
                .Where(flowStep => !flowStep.StartsWith("Confirm the reported behavior matches this documented issue:", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (actionableFlow.Length == 0) return curatedPath.ToArray();

            return actionableFlow
                .Select((flowStep, index) =>
                {
                    var flow = flowStep.Trim();
                    var detail = FlowStepDetail(flow);
                    var expectedOutcomeStart = detail.IndexOf("\nExpected outcome:", StringComparison.OrdinalIgnoreCase);
                    var expectedResult = string.Empty;
                    if (expectedOutcomeStart >= 0)
                    {
                        expectedResult = detail[(expectedOutcomeStart + "\nExpected outcome:".Length)..].Trim();
                        detail = detail[..expectedOutcomeStart].TrimEnd();
                    }

                    return new OperationsInvestigationStepDto(
                        index + 1,
                        KnowledgeFlowCategory(flow) switch
                        {
                            "scope" or "source" => "Validation",
                            "compare" => "Decision",
                            "sync" => "Resolution",
                            "destination" => "Verification",
                            "technical" => "Technical Check",
                            "escalation" => "Escalation",
                            _ => "Validation"
                        },
                        FlowStepTitle(flow),
                        detail,
                        string.Empty,
                        expectedResult,
                        string.Empty,
                        string.Empty);
                })
                .ToArray();
        }

        var hasDetailedCuratedChecks = curatedPath.Any(step =>
            (step.Phase is "Validation" or "Verification")
            && step.Detail.Length >= 110
            && step.ExpectedResult.Length >= 60);
        var steps = hasDetailedCuratedChecks
            ? curatedPath.ToList()
            : curatedPath.Where(step => step.Phase is not ("Issue" or "Validation" or "Verification")).ToList();
        var insertAt = steps.FindIndex(step => step.Phase is "Resolution" or "Escalation");
        if (insertAt < 0) insertAt = steps.Count;
        foreach (var relatedPlaybook in relatedPlaybooks)
        {
            foreach (var flowStep in relatedPlaybook.InvestigationFlow)
            {
                var flow = flowStep.Trim();
                var instruction = FlowStepDetail(flow);
                var category = KnowledgeFlowCategory(flow);
                if (steps.Any(step => string.Equals(step.Detail.Trim(), instruction, StringComparison.OrdinalIgnoreCase))) continue;

                var phase = category switch
                {
                    "scope" => "Validation",
                    "source" => "Validation",
                    "compare" => "Decision",
                    "sync" => "Resolution",
                    "destination" => "Verification",
                    "technical" => "Technical Check",
                    "escalation" => "Escalation",
                    _ => "Validation"
                };

                var title = FlowStepTitle(flow);
                steps.Insert(insertAt, new OperationsInvestigationStepDto(
                    0,
                    phase,
                    title,
                    instruction,
                    string.Empty,
                    string.Empty,
                    string.Empty,
                    string.Empty));
                insertAt++;
            }
        }

        return steps.Select((step, index) => step with { Step = index + 1 }).ToArray();
    }

    private static string FlowStepTitle(string instruction)
    {
        var titleLine = instruction.IndexOf('\n');
        if (titleLine >= 0) return instruction[..titleLine].Trim();

        var text = Regex.Replace(instruction.Trim(), @"^(?:step\s+\d+[:.)-]?\s*|case\s+[a-z0-9]+[:.)-]?\s*)", string.Empty, RegexOptions.IgnoreCase);
        var words = Regex.Matches(text, @"[\p{L}\p{N}][\p{L}\p{N}'/-]*")
            .Cast<Match>()
            .Select(match => match.Value)
            .ToArray();
        if (words.Length <= 5) return text.TrimEnd('.', ':', ';');

        var label = string.Join(' ', words.Take(5));
        return $"{label}…";
    }

    private static string FlowStepDetail(string instruction)
    {
        var titleLine = instruction.IndexOf('\n');
        return titleLine >= 0 ? instruction[(titleLine + 1)..].Trim() : instruction.Trim();
    }

    private static string? KnowledgeFlowCategory(string flowStep)
    {
        var heading = flowStep.Split('\n', 2)[0].Trim();
        if (Regex.IsMatch(heading, @"^(?:L[12]\s*[·-]\s*)?(?:escalat\w*|route to)\b", RegexOptions.IgnoreCase))
            return "escalation";
        if (ContainsAny(flowStep, "investigate http 400", "technical check", "l2 — investigate"))
            return "technical";
        if (ContainsAny(flowStep, "whitelist", "web-filtering bypass", "exclude each of these"))
            return "sync";
        if (ContainsAny(flowStep, "validate the fix", "validate resolution", "retest", "confirm successful portal access"))
            return "destination";
        if (ContainsAny(flowStep, "perform fix", "mitigation", "restart application", "rollback deployment", "clear cache", "fix configuration"))
            return "sync";
        if (ContainsAny(flowStep, "l2 ·", "l2 —"))
            return "technical";
        if (ContainsAny(flowStep, "prerequisite", "gather", "identify", "scope", "reproduce", "symptom"))
            return "scope";
        if (ContainsAny(flowStep, "destination"))
            return "destination";
        if (ContainsAny(flowStep, "verify", "validate", "current state", "source system"))
            return "source";
        if (ContainsAny(flowStep, "compare", "mismatch", "discrepancy"))
            return "compare";
        if (ContainsAny(flowStep, "trigger", "synchronization", "export", "re-send", "resend"))
            return "sync";
        return null;
    }

    private static SupportModuleKnowledge? FindRelevantKnowledge(
        OperationsModule module,
        string issue,
        IReadOnlyList<SupportModuleKnowledge> knowledge)
    {
        var preferredKey = module.Key switch
        {
            "ticket-case-visibility" => "service-tickets",
            "facility-badge-access" when ContainsAny(issue, "ticket", "case", "remote", "hands", "request", "create", "work", "order") => "service-tickets",
            "roles-permissions" or "login-authentication" or "account-migration" => "user-management",
            "site-location" or "inventory-space" when ContainsAny(issue, "ticket", "case", "remote", "hands", "request") => "service-tickets",
            _ => null
        };

        if (preferredKey is not null)
        {
            var preferred = knowledge.FirstOrDefault(item =>
                string.Equals(item.Key, preferredKey, StringComparison.OrdinalIgnoreCase));
            if (preferred is not null && preferred.Sections.Any(section => section.Items.Count > 0))
                return preferred;
        }

        var terms = Terms(issue);
        return knowledge
            .Where(item => item.Sections.Any(section => section.Status != "Not documented" && section.Items.Count > 0))
            .Select(item => new
            {
                Module = item,
                Score = terms.Count(term => KnowledgeText(item).Contains(term, StringComparison.OrdinalIgnoreCase))
            })
            .Where(item => item.Score > 0)
            .OrderByDescending(item => item.Score)
            .Select(item => item.Module)
            .FirstOrDefault();
    }

    private static string KnowledgeText(SupportModuleKnowledge module)
        => string.Join(' ', new[] { module.Name, module.Purpose }.Concat(module.Sections
            .Where(section => section.Status != "Not documented")
            .SelectMany(section => section.Items)
            .Select(item => $"{item.Title} {item.Description} {item.BusinessValue}")));

    private static string? FindKnowledgeIssueType(SupportModuleKnowledge? knowledge, string issue)
    {
        if (knowledge is null) return null;
        return KnowledgeItems(knowledge, "documented-incident-patterns", "common-incidents")
            .Select(item => new
            {
                Item = item,
                Score = Terms($"{item.Title} {item.Description}")
                    .Count(term => issue.Contains(term, StringComparison.OrdinalIgnoreCase))
            })
            .Where(item => item.Score > 0)
            .OrderByDescending(item => item.Score)
            .Select(item => item.Item.Title)
            .FirstOrDefault();
    }

    private static OperationsInvestigationStepDto[] BuildInvestigationPath(
        OperationsModule module,
        string description,
        string issueType,
        SupportModuleKnowledge? knowledge,
        IReadOnlyList<SupportModuleKnowledge> allKnowledge)
    {
        var focus = $"{description} {issueType}".ToLowerInvariant();
        List<InvestigationStepContent> sourceChecks = module.Key == "facility-badge-access"
                                                      && ContainsAny(focus, "remote hands", "remote hand", "smart hands")
            ? BuildRemoteHandsChecks(module, allKnowledge)
            : knowledge is null ? [] : SelectKnowledgeChecks(knowledge, focus);
        var isMigrationApprovalSync = ContainsAny(focus, "approve additional charge", "additional charge")
                                      && ContainsAny(focus, "insite")
                                      && ContainsAny(focus, "remote hands", "remote hand", "migration", "migrat");

        var steps = new List<OperationsInvestigationStepDto>();
        steps.Add(new OperationsInvestigationStepDto(
            1,
            "Issue",
            "Confirm the reported symptom",
            $"Record the affected workflow, scope, and expected versus actual behavior for {issueType}.",
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty));

        if (isMigrationApprovalSync)
        {
            steps.Add(new OperationsInvestigationStepDto(
                steps.Count + 1,
                "Priority check",
                "Verify Approve Additional Charge permission in InSite",
                "For a migrated user whose Remote Hands request incorrectly asks for approval, compare the expected permission with the user's effective InSite permission. Trace the migration role mapping and authorization export/event if it is missing.",
                "Check the migrated user's permission in InSite and the corresponding source role/mapping.",
                "The permission is present in InSite and the request does not ask for approval solely because it is missing.",
                "Capture the user's role, migration time, permission mapping, and export/event outcome. Route to the User Management, Integration, and InSite owners. Do not approve the request as a workaround.",
                string.Empty));
        }

        // Use the selected KB checks as the investigation itself. The old path
        // calculated these checks but then discarded them and showed the same
        // module-level validation/synchronization template for every issue.
        if (sourceChecks.Count > 0)
        {
            foreach (var check in sourceChecks)
            {
                var instruction = string.IsNullOrWhiteSpace(check.Purpose) ? check.Title : check.Purpose.Trim();
                var phase = KnowledgeStepPhase(check);
                steps.Add(new OperationsInvestigationStepDto(
                    steps.Count + 1,
                    phase,
                    check.Title,
                    instruction,
                    string.Empty,
                    check.ExpectedResult,
                    check.IfFailed ?? string.Empty,
                    string.Empty));
            }

            return steps.ToArray();
        }

        // If no issue-specific KB checks matched, use this module's authored
        // investigation flow instead of repeating a generic five-step template.
        foreach (var instruction in module.InvestigationFlow)
        {
            var detail = instruction.Trim();
            steps.Add(new OperationsInvestigationStepDto(
                steps.Count + 1,
                KnowledgeFlowCategory(detail) switch
                {
                    "scope" or "source" => "Validation",
                    "compare" => "Decision",
                    "sync" => "Resolution",
                    "destination" => "Verification",
                    "escalation" => "Escalation",
                    _ => "Validation"
                },
                FlowStepTitle(detail),
                detail,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty));
        }
        return steps.ToArray();
    }

    private static string KnowledgeStepPhase(InvestigationStepContent check)
    {
        var content = $"{check.Title} {check.Purpose} {check.Detail}";
        if (ContainsAny(content, "escalat", "route to", "owning team")) return "Escalation";
        if (ContainsAny(content, "resolve", "recovery", "corrective action", "re-import", "resend")) return "Resolution";
        if (ContainsAny(content, "verify", "confirm", "compare", "trace", "validate", "check whether", "expected result")) return "Verification";
        return "Validation";
    }

    private static string InvestigationDifficulty(
        OperationsModule module,
        IReadOnlyList<OperationsTheme> themes)
    {
        var distinctAreas = themes.SelectMany(theme => theme.InvestigationAreas)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();
        var score = distinctAreas > 0 ? distinctAreas : module.Dependencies.Length;
        return score >= 6 ? "Complex" : score >= 3 ? "Moderate" : "Straightforward";
    }

    private static string OutcomeLabel(string resolutionCategory) =>
        resolutionCategory.ToLowerInvariant() switch
        {
            var value when value.Contains("resynchron") || value.Contains("sync") => "Data synchronized",
            var value when value.Contains("access") || value.Contains("permission") => "Access corrected",
            var value when value.Contains("configuration") || value.Contains("mapping") => "Configuration corrected",
            var value when value.Contains("data") || value.Contains("record") => "Data corrected",
            var value when value.Contains("workaround") => "Workaround restored service",
            var value when value.Contains("code") || value.Contains("release") => "Code change applied",
            var value when value.Contains("information") || value.Contains("guidance") => "Guidance resolved request",
            _ => "Issue resolved through " + resolutionCategory
        };

    private static List<InvestigationStepContent> BuildRemoteHandsChecks(
        OperationsModule module,
        IReadOnlyList<SupportModuleKnowledge> allKnowledge)
    {
        var userKnowledge = allKnowledge.FirstOrDefault(item => item.Key == "user-management");
        var ticketKnowledge = allKnowledge.FirstOrDefault(item => item.Key == "service-tickets");
        var userChecks = userKnowledge is null ? [] : KnowledgeItems(userKnowledge, "support-checks");
        var ticketChecks = ticketKnowledge is null ? [] : KnowledgeItems(ticketKnowledge, "support-checks");
        var steps = new List<InvestigationStepContent>();

        var userExists = userChecks.FirstOrDefault(item => item.Title.Contains("user exists", StringComparison.OrdinalIgnoreCase));
        var role = userChecks.FirstOrDefault(item => item.Title.Contains("role assignment", StringComparison.OrdinalIgnoreCase));
        if (userExists is not null || role is not null)
        {
            var evidence = new[] { userExists, role }.Where(item => item is not null).ToArray();
            steps.Add(new InvestigationStepContent(
                "Verify user access",
                string.Join(" ", evidence.Select(item => item!.Description)),
                string.Join(" ", evidence.Select(item => item!.BusinessValue)),
                string.Join(" ", evidence.Select(item => item!.Title)),
                "Seeded KB: User Management Support Checks",
                "If the user is absent or the required role is missing, route to the User Management / Access owner.",
                "Continue to location visibility checks."));
        }

        var locationCheck = module.L1Checks.FirstOrDefault(check =>
            ContainsAny(check, "location", "site"));
        if (locationCheck is not null)
        {
            steps.Add(new InvestigationStepContent(
                "Verify location visibility",
                locationCheck,
                ExpectedOperationalResult("location visibility"),
                locationCheck,
                "Operational learnings",
                "If the intended site is missing, check the account and location mapping with the Inventory owner.",
                "Continue to account mapping."));
        }

        var accountMapping = userChecks.FirstOrDefault(item =>
            item.Title.Contains("Inventory account mapping", StringComparison.OrdinalIgnoreCase));
        if (accountMapping is not null)
        {
            steps.Add(new InvestigationStepContent(
                "Verify account mapping",
                accountMapping.Description,
                accountMapping.BusinessValue,
                accountMapping.Title,
                "Seeded KB: User Management Support Checks",
                "If the hierarchy or location mapping is absent, route the mapping evidence to the Inventory owner.",
                "Continue to ticket routing and synchronization."));
        }

        var routing = ticketChecks.FirstOrDefault(item =>
            item.Title.Contains("ticket-type routing", StringComparison.OrdinalIgnoreCase));
        var delivery = ticketChecks.FirstOrDefault(item =>
            item.Title.Contains("event delivery", StringComparison.OrdinalIgnoreCase));
        if (routing is not null || delivery is not null)
        {
            var evidence = new[] { routing, delivery }.Where(item => item is not null).ToArray();
            steps.Add(new InvestigationStepContent(
                "Verify ticket routing and synchronization",
                string.Join(" ", evidence.Select(item => item!.Description)),
                string.Join(" ", evidence.Select(item => item!.BusinessValue)),
                string.Join(" ", evidence.Select(item => item!.Title)),
                "Seeded KB: Service Ticket Support Checks",
                "If routing or event delivery failed, route the target-system and delivery evidence to the Service Tickets owner.",
                "If the request is still unresolved, escalate with the captured evidence."));
        }

        return steps;
    }

    private static List<InvestigationStepContent> SelectKnowledgeChecks(
        SupportModuleKnowledge knowledge,
        string focus)
    {
        var supportChecks = KnowledgeItems(knowledge, "support-checks");
        var validationChecks = KnowledgeItems(knowledge, "existing-validation-processes");
        var resolutionPatterns = KnowledgeItems(knowledge, "resolution-patterns", "repeated-investigations");
        var selected = new List<SupportKnowledgeItem>();

        void AddFirst(params string[] terms)
        {
            var candidate = supportChecks.FirstOrDefault(item =>
                !selected.Contains(item)
                && ContainsAny($"{item.Title} {item.Description} {item.BusinessValue}", terms));
            if (candidate is not null) selected.Add(candidate);
        }

        AddFirst("capture", "classify", "record whether");
        if (knowledge.Key == "user-management"
            && ContainsAny(focus, "migrat", "onboard", "import"))
        {
            AddFirst("account migration");
            AddFirst("user exists");
            AddFirst("role assignment");
            AddFirst("inventory account mapping", "hierarchy");
            AddFirst("service bus", "synchronization");
        }
        else if (knowledge.Key == "user-management")
        {
            AddFirst("user exists");
            AddFirst("role assignment");
            AddFirst("account association");
            AddFirst("authorization export");
            AddFirst("synchronization");
        }
        else if (ContainsAny(focus, "stale", "missing", "not appear", "not visible", "visibility"))
        {
            AddFirst("source-of-truth", "cache record", "source case");
            AddFirst("service bus", "dead-letter", "delivery", "retry");
            AddFirst("import", "hierarchy", "re-import");
        }
        else if (ContainsAny(focus, "status", "review", "awaiting", "incorrect"))
        {
            AddFirst("source status", "status/reason");
            AddFirst("carma", "status mapping", "event payload");
            AddFirst("mapped fields", "field mapping");
        }
        else if (ContainsAny(focus, "create", "creation", "remote hands", "request"))
        {
            AddFirst("ticket type", "target system", "routing");
            AddFirst("account/site", "visibility permission", "selected account");
            AddFirst("creation permission", "deployed version", "creation regression");
            AddFirst("service bus", "work-order", "delivery");
        }
        else if (ContainsAny(focus, "visibility", "access", "location", "site"))
        {
            AddFirst("account/site", "selected location", "visibility permission");
            AddFirst("permission scope", "account-level tags", "account selection");
            AddFirst("source case", "cache record");
            AddFirst("location mapping", "hierarchy");
        }
        else if (ContainsAny(focus, "migration", "migrat", "onboard", "import"))
        {
            AddFirst("user exists", "account migrated", "import status");
            AddFirst("role assignment", "permission mapping");
            AddFirst("account association", "hierarchy");
            AddFirst("synchronization", "export status");
        }
        else
        {
            AddFirst("ticket type", "target system", "routing");
            AddFirst("account/site", "selected account");
            AddFirst("source case", "cache record", "synchronization");
            AddFirst("service bus", "status", "validation");
        }

        if (selected.Count < 3)
        {
            foreach (var item in supportChecks.Concat(validationChecks).Concat(resolutionPatterns))
            {
                if (selected.Contains(item)) continue;
                selected.Add(item);
                if (selected.Count >= 4) break;
            }
        }

        return selected.Take(4).Select(item =>
        {
            var title = StripLevelPrefix(item.Title);
            return new InvestigationStepContent(
                title,
                string.IsNullOrWhiteSpace(item.Description) ? title : item.Description,
                string.IsNullOrWhiteSpace(item.BusinessValue)
                    ? ExpectedKnowledgeResult(item)
                    : item.BusinessValue,
                $"{item.Title} {item.Description}",
                "Seeded KB: Support Checks",
                KnowledgeFailureAction(item, knowledge),
                null);
        }).ToList();
    }

    private static string KnowledgeFailureAction(SupportKnowledgeItem item, SupportModuleKnowledge knowledge)
    {
        var content = $"{item.Title} {item.Description}".ToLowerInvariant();
        if (ContainsAny(content, "ticket-type routing", "target case system"))
            return "If the target does not match the ticket type, route the mapping issue to the Service Tickets owner.";
        if (ContainsAny(content, "creation permission", "deployed version"))
            return "If permission scope or version is incorrect, route the evidence to the Service Management owner; the documented fix is version 1.12.2.";
        if (ContainsAny(content, "visibility permission", "account/site"))
            return "If scope or permission is incorrect, route to Access & Permissions; otherwise continue to the next documented check.";
        if (ContainsAny(content, "cache record", "source case"))
            return "If the source case exists but the portal cache is stale, verify delivery and account import before using the documented re-import recovery.";
        if (ContainsAny(content, "service bus", "dead-letter", "delivery", "retry"))
            return "If delivery failed or the message is dead-lettered, route the event evidence to the integration owner.";
        if (ContainsAny(content, "account import", "hierarchy migration"))
            return "If the account import or hierarchy is incomplete, use the documented account re-import recovery or route the hierarchy gap to the migration owner.";
        if (ContainsAny(content, "status/reason", "carma", "status mismatch"))
            return "If the source and displayed status differ, verify the authoritative status in GSN and route mapping/event evidence to the owning team.";
        if (knowledge.Key == "user-management" && ContainsAny(content, "role", "authorization", "permission"))
            return "If the user or role is missing, route the account and role evidence to the User Management / Access owner.";
        if (knowledge.Key == "user-management" && ContainsAny(content, "account", "inventory"))
            return "If the association or hierarchy is incorrect, route the mapping evidence to the Inventory / Migration owner.";
        return string.Empty;
    }

    private static IReadOnlyList<SupportKnowledgeItem> KnowledgeItems(
        SupportModuleKnowledge knowledge,
        params string[] sectionKeys)
        => knowledge.Sections
            .Where(section => section.Status != "Not documented"
                              && sectionKeys.Contains(section.Key, StringComparer.OrdinalIgnoreCase))
            .OrderBy(section => section.DisplayOrder)
            .SelectMany(section => section.Items.OrderBy(item => item.DisplayOrder))
            .ToArray();

    private static string StripLevelPrefix(string title)
        => Regex.Replace(title.Trim(), @"^L[12]:\s*", string.Empty, RegexOptions.IgnoreCase).Trim();

    private static string ExpectedKnowledgeResult(SupportKnowledgeItem item)
    {
        var content = $"{item.Title} {item.Description}".ToLowerInvariant();
        if (ContainsAny(content, "ticket type", "routing", "target system"))
            return "The request is routed to the documented case system for its ticket type.";
        if (ContainsAny(content, "account", "site", "location", "hierarchy"))
            return "The account and site match the requester's intended scope.";
        if (ContainsAny(content, "permission", "role", "authorization"))
            return "The assigned role and permission allow the requested action in that scope.";
        if (ContainsAny(content, "cache", "source case", "source-of-truth"))
            return "The source case exists and its latest state is reflected in the portal.";
        if (ContainsAny(content, "service bus", "dead-letter", "delivery", "retry", "synchronization"))
            return "The update was delivered and processed without a relevant dead-letter or failed handoff.";
        if (ContainsAny(content, "status", "carma", "mapping"))
            return "The source status and mapped portal status agree.";
        if (ContainsAny(content, "import", "migrat"))
            return "The expected account, user, and migration/import records are present.";
        return "The documented check confirms the expected workflow state.";
    }

    private static string ExpectedOperationalResult(string step)
    {
        if (ContainsAny(step, "location", "site"))
            return "The selected location is visible and belongs to the intended account.";
        if (ContainsAny(step, "approv"))
            return "The approval state and next approver are identified.";
        if (ContainsAny(step, "fulfil", "work-order", "work order"))
            return "The fulfilment record exists in its owning system and its status matches the portal.";
        if (ContainsAny(step, "account"))
            return "The request is linked to the intended account and site.";
        if (ContainsAny(step, "routing", "request type"))
            return "The request type is routed to the documented target system.";
        return "The documented workflow state and the observed state are compared.";
    }

    private sealed record InvestigationStepContent(
        string Title,
        string Purpose,
        string ExpectedResult,
        string Detail,
        string Source,
        string? IfFailed = null,
        string? IfPassed = null);

    private static IReadOnlyList<OperationsCountDto> TopBusinessAreas(IEnumerable<ThemeGroup> groups, int take)
        => groups
            .SelectMany(group => group.Theme.InvestigationAreas.Select(area => new
            {
                Area = MapBusinessArea(area),
                Count = group.Incidents.Count
            }))
            .GroupBy(item => item.Area, StringComparer.OrdinalIgnoreCase)
            .Select(group => new OperationsCountDto(group.Key, group.Sum(item => item.Count)))
            .OrderByDescending(item => item.Count)
            .ThenBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
            .Take(take)
            .ToArray();

    private static string MapBusinessArea(string area)
    {
        if (ContainsAny(area, "sync", "integration", "event", "api", "delivery", "retry", "queue", "batch", "job"))
            return "Synchronization Records";
        if (ContainsAny(area, "migrat", "wave", "import", "cutover", "onboard"))
            return "Migration Records";
        if (ContainsAny(area, "permission", "role", "author", "access", "entitle", "sso", "login"))
            return "Authorization Records";
        if (ContainsAny(area, "ticket", "case", "request", "work order", "approval", "approver"))
            return "Ticket Records";
        if (ContainsAny(area, "inventory", "space", "location", "site", "badge", "visitor", "facility", "cross connect", "carma", "insite"))
            return "Inventory Records";
        if (ContainsAny(area, "account", "hierarchy", "contact"))
            return "Account Records";
        return "User Records";
    }

    private static bool ContainsAny(string value, params string[] terms)
        => terms.Any(term => value.Contains(term, StringComparison.OrdinalIgnoreCase));

    private async Task<Snapshot> BuildSnapshotAsync(CancellationToken cancellationToken)
    {
        var incidents = await _repository.GetAllAsync(cancellationToken);
        var moduleSets = new List<ModuleSnapshot>();
        var groups = new List<ThemeGroup>();

        var bucket = incidents
            .GroupBy(incident => NormalizeCategory(incident.BusinessCategory), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.OrdinalIgnoreCase);

        foreach (var module in OperationsCatalog.Modules)
        {
            if (!bucket.TryGetValue(module.Category, out var moduleIncidents))
            {
                moduleIncidents = incidents.Where(incident =>
                    string.Equals(NormalizeCategory(incident.BusinessCategory), module.Category, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(incident.BusinessCategory, module.Name, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            var assignments = moduleIncidents
                .Select(incident => new { Incident = incident, Theme = BestTheme(module, incident) })
                .ToList();

            foreach (var theme in module.Themes)
            {
                var matches = assignments
                    .Where(item => item.Theme is not null && item.Theme.Key == theme.Key)
                    .Select(item => item.Incident)
                    .ToList();
                groups.Add(new ThemeGroup(module, theme, matches));
            }

            moduleSets.Add(new ModuleSnapshot(module, moduleIncidents));
        }

        // Incidents that do not map to any curated theme still count towards their module.
        var unmatched = incidents.Where(incident =>
            !moduleSets.Any(module => module.Incidents.Contains(incident))).ToList();
        if (unmatched.Count > 0)
        {
            var general = moduleSets.First(module => module.Module.Key == "general-support");
            general.Incidents.AddRange(unmatched);
        }

        return new Snapshot(incidents, moduleSets, groups);
    }

    private static OperationsTheme? BestTheme(OperationsModule module, Incident incident)
    {
        var text = $"{incident.ShortDescription} {incident.SimilarityCluster} {incident.ResolutionCategory}".ToLowerInvariant();
        var best = module.Themes
            .Select(theme => new
            {
                Theme = theme,
                Score = theme.Keywords.Count(keyword =>
                    keyword.Length > 2 && text.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            })
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Theme.Title, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
        return best is not null && best.Score > 0 ? best.Theme : null;
    }

    private static string NormalizeCategory(string? category)
    {
        var label = category?.Trim() ?? string.Empty;
        return CategoryAliases.TryGetValue(label, out var mapped) ? mapped : label;
    }

    private static HashSet<string> Terms(string text)
        => Regex.Matches(text.ToLowerInvariant(), "[a-z0-9]{3,}")
            .Cast<Match>()
            .Select(match => match.Value)
            .Where(term => !StopWords.Contains(term))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static IReadOnlyList<OperationsCountDto> TopModules(Snapshot snapshot, int take)
        => snapshot.Modules
            .Where(module => module.IncidentCount > 0)
            .Select(module => new OperationsCountDto(module.Module.Name, module.IncidentCount))
            .OrderByDescending(item => item.Count)
            .ThenBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
            .Take(take)
            .ToArray();

    private static IReadOnlyList<OperationsCountDto> TopCategories(Snapshot snapshot, int take)
        => snapshot.Incidents
            .Select(incident => NormalizeCategory(incident.BusinessCategory))
            .Where(value => value.Length > 0)
            .GroupBy(value => value, StringComparer.OrdinalIgnoreCase)
            .Select(group => new OperationsCountDto(group.Key, group.Count()))
            .OrderByDescending(item => item.Count)
            .ThenBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
            .Take(take)
            .ToArray();

    private static IReadOnlyList<OperationsCountDto> CountBy(
        IEnumerable<Incident> incidents, Func<Incident, string> selector, string fallback, int take)
        => incidents
            .Select(incident => selector(incident)?.Trim() ?? string.Empty)
            .Select(value => value.Length == 0 ? fallback : value)
            .GroupBy(value => value, StringComparer.OrdinalIgnoreCase)
            .Select(group => new OperationsCountDto(group.Key, group.Count()))
            .OrderByDescending(item => item.Count)
            .ThenBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
            .Take(take)
            .ToArray();

    private static IReadOnlyList<OperationsTrendPointDto> MonthlyTrend(IEnumerable<Incident> incidents)
        => incidents
            .GroupBy(incident => new DateTime(incident.OpenedDate.Year, incident.OpenedDate.Month, 1))
            .OrderBy(group => group.Key)
            .Select(group => new OperationsTrendPointDto(group.Key.ToString("yyyy-MM"), group.Count()))
            .ToArray();

    private static string TrendFor(IReadOnlyCollection<Incident> incidents)
    {
        var months = incidents
            .Select(incident => new DateTime(incident.OpenedDate.Year, incident.OpenedDate.Month, 1))
            .Distinct()
            .OrderBy(month => month)
            .ToArray();
        if (months.Length < 2) return "Insufficient history";

        var previous = incidents.Count(incident =>
            incident.OpenedDate.Year == months[^2].Year && incident.OpenedDate.Month == months[^2].Month);
        var current = incidents.Count(incident =>
            incident.OpenedDate.Year == months[^1].Year && incident.OpenedDate.Month == months[^1].Month);

        return current > previous ? "Rising" : current < previous ? "Falling" : "Stable";
    }

    private static double Readiness(OperationsModule module)
    {
        var score = 0;
        if (module.MonitoringSources.Length > 0) score += 25;
        if (module.Runbooks.Length > 0) score += 25;
        if (module.L1Checks.Length > 0 && module.L2Checks.Length > 0) score += 25;
        if (module.InvestigationFlow.Length > 0 && module.CommonFailureAreas.Length > 0) score += 25;
        return score;
    }

    private static OperationsReferenceDto[] References(string[] values, string status, string description = "")
        => values.Select(value => new OperationsReferenceDto(value, description, status)).ToArray();

    private sealed record ThemeGroup(OperationsModule Module, OperationsTheme Theme, List<Incident> Incidents)
    {
        public OperationsThemeDto ToDto()
            => new(
                $"{Module.Key}:{Theme.Key}",
                Theme.Title,
                Module.Name,
                Module.Key,
                Module.Category,
                Incidents.Count,
                TrendFor(Incidents),
                Module.EscalationTeam,
                Theme.ResolutionCategory,
                Theme.InvestigationAreas);

        public OperationsAutomationOpportunityDto ToOpportunity()
            => new(
                $"{Module.Key}:{Theme.Key}",
                Module.Name,
                Module.Key,
                Theme.ManualActivity,
                Incidents.Count == 0
                    ? "Baseline unavailable"
                    : $"~{Incidents.Average(incident => incident.EffortHours):0.0} hours per investigation (estimated)",
                "Validate with an automation pilot",
                "Measure against the current workflow baseline",
                Theme.ExpectedBenefit,
                Incidents.Count,
                Theme.SuggestedOpportunity,
                Theme.ExpectedBenefit,
                Priority(Incidents.Count),
                Theme.Readiness,
                $"Aggregated historical pattern for {Module.Name}; validate feasibility with the owning team.");
    }

    private sealed class ModuleSnapshot(OperationsModule module, List<Incident> incidents)
    {
        public OperationsModule Module { get; } = module;
        public List<Incident> Incidents { get; } = incidents;
        public int IncidentCount => Incidents.Count;

        public OperationsModuleCardDto ToCard()
        {
            var themeCount = 0;
            var opportunityCount = 0;
            foreach (var theme in Module.Themes)
            {
                if (Incidents.Any(incident => BestTheme(Module, incident)?.Key == theme.Key))
                {
                    themeCount++;
                    if (!string.IsNullOrWhiteSpace(theme.SuggestedOpportunity)) opportunityCount++;
                }
            }

            return new OperationsModuleCardDto(
                Module.Key,
                Module.Name,
                Module.Purpose,
                IncidentCount,
                themeCount,
                themeCount,
                opportunityCount,
                Readiness(Module),
                Module.EscalationTeam,
                Module.Dependencies,
                InvestigationPlaybookCatalog.ForModule(Module.Key));
        }
    }

    private sealed record Snapshot(
        IReadOnlyList<Incident> Incidents,
        List<ModuleSnapshot> Modules,
        List<ThemeGroup> Groups);

    private static string Priority(int occurrences)
        => occurrences >= 30 ? "High" : occurrences >= 10 ? "Medium" : "Low";
}
