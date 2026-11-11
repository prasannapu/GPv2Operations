using System.Globalization;
using System.Text.RegularExpressions;
using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Application.Models;
using IncidentIntelligence.Domain.Entities;

namespace IncidentIntelligence.Application.Services;

public sealed class SupportIntelligenceService : ISupportIntelligenceService
{
    private sealed record RankedModule(
        ModuleProfile Profile,
        SupportModuleKnowledge? Knowledge,
        List<Incident> Incidents,
        int ProfileMatch,
        int IncidentMatch,
        int Score);

    private sealed record ModuleProfile(
        string Name,
        string[] BusinessCategories,
        string[] Dependencies,
        string[] KnownChecks,
        string[] AutomationIdeas,
        string[] L1Checks,
        string[] L2Checks);

    private static readonly ModuleProfile[] Profiles =
    {
        new(
            "User Management",
            ["Roles & Permissions", "Account Migration & Onboarding", "User Management"],
            ["Inventory API", "Global SSO", "Azure Service Bus", "Export Service", "GSN", "Workato", "InSite"],
            ["Verify user exists", "Verify account migration", "Verify role assignment", "Verify account association"],
            ["Post-migration user/role/permission reconciliation", "Export Service health monitoring", "Permission drift detection", "User profile validation", "Inventory vs User Management reconciliation"],
            ["Verify user exists", "Verify account migrated", "Verify role assignment", "Verify account association"],
            ["Verify export status", "Verify synchronization status", "Verify authorization export", "Verify Inventory account mapping", "Verify Service Bus processing"]),
        new(
            "Service Tickets",
            ["Ticket & Case Visibility"],
            ["GPv2", "Service Management API", "Cosmos DB", "Azure Service Bus", "GSN", "InSite 1.0", "Telx SFDC", "Workato", "Carma"],
            ["Capture ticket number, type, account, site, and expected versus displayed state", "Confirm target case system", "Check account/site context and visibility permission"],
            ["Ticket visibility scoping (Strict RBAC Option 1)", "Ticket cache self-healing (SM-2748)", "Status-mapping normalization", "Synthetic ticket-creation monitoring", "Field-mapping contract tests"],
            ["Capture ticket type, account, site, timestamp, and expected state", "Confirm ticket-type routing and visibility permission", "Record whether failure is creation, visibility, freshness, status, or action permission"],
            ["Compare GPv2 cache with source-of-truth case", "Check Service Bus retries and dead-letter evidence", "Check account import and hierarchy", "Compare GSN status/reason with GPv2 and Carma", "Validate system-specific field mapping"]),
        new(
            "Sites & Locations",
            ["Site & Location Visibility"],
            ["GPv2", "InSite", "GSN", "Inventory"],
            ["Verify customer and site identifiers", "Compare expected and displayed location", "Capture the source record and timestamp"],
            ["Site and location mismatch report", "Hierarchy change monitoring"],
            ["Verify account and site", "Verify location identifier", "Capture the displayed value"],
            ["Compare source and portal mappings", "Check last update or sync evidence", "Route correction to the source owner"]),
        new(
            "Inventory",
            ["Inventory & Space Data"],
            ["CARMA", "iTRACS", "InSite", "GSN"],
            ["Verify site, space, and record identifiers", "Capture expected and displayed inventory values", "Avoid source changes without owner approval"],
            ["Inventory mismatch report", "Sync freshness monitoring", "Duplicate or orphan record review"],
            ["Verify site and inventory reference", "Capture affected order or location", "Record expected versus actual data"],
            ["Compare source records", "Check sync freshness evidence", "Escalate correction to the system owner"]),
        new(
            "GOM",
            ["GOM"],
            ["GOM source system and owner: confirm"],
            ["Capture incident number and affected workflow", "Confirm what GOM refers to with the client owner"],
            ["Add a verified GOM category mapping after owner review"],
            ["Capture incident and affected workflow", "Record expected versus actual behavior"],
            ["Confirm GOM system and owner", "Collect approved diagnostic evidence", "Escalate without assuming integration behavior"]),
        new(
            "Notifications",
            ["Reporting & Notifications"],
            ["GPv2 notification service and delivery channel: confirm"],
            ["Capture notification type, recipient, timestamp, and expected delivery", "Verify the related incident or report"],
            ["Notification delivery reconciliation", "Delivery failure alert coverage", "Recipient and subscription validation"],
            ["Verify notification type and recipient", "Capture expected versus actual delivery", "Record incident or report reference"],
            ["Check approved delivery and subscription evidence", "Confirm service owner and integration path", "Escalate delivery or configuration changes"]),
        new(
            "Login & Authentication",
            ["Login & Authentication", "Authentication"],
            ["Login Service", "SSO", "Customer Authorisation", "Service Bus"],
            ["Capture user, time, and exact error", "Confirm login method and affected account", "Use approved account recovery procedures"],
            ["Login and OTP synthetic coverage", "Authentication failure evidence pack", "Identity sync discrepancy review"],
            ["Verify user and account", "Capture exact error and timestamp", "Confirm login method"],
            ["Collect approved SSO or OTP diagnostics", "Check service status with the owning team", "Escalate recovery or identity changes"])
    };

    private readonly IIncidentRepository _repository;
    private readonly ISupportKnowledgeRepository _knowledgeRepository;

    public SupportIntelligenceService(IIncidentRepository repository, ISupportKnowledgeRepository knowledgeRepository)
    {
        _repository = repository;
        _knowledgeRepository = knowledgeRepository;
    }

    public async Task<SupportDashboardDto> GetDashboardAsync(CancellationToken cancellationToken = default)
    {
        var incidents = await _repository.GetAllAsync(cancellationToken);
        var knowledgeModules = await _knowledgeRepository.GetAllAsync(cancellationToken);
        var knowledgeSections = knowledgeModules.SelectMany(module => module.Sections).ToList();
        var moduleIncidentCounts = Profiles.ToDictionary(
            profile => profile.Name,
            profile => incidents.Count(incident => Matches(profile, incident)));
        var sectionCount = knowledgeSections.Count;
        var documentedSectionCount = knowledgeModules.Sum(module =>
        {
            var incidentCount = moduleIncidentCounts.GetValueOrDefault(module.Name);
            return module.Sections.Count(section => section.Status != "Not documented"
                || (incidentCount > 0 && IsHistoricalSection(section.Key)));
        });
        var derivedKnowledgeAssets = moduleIncidentCounts.Where(pair => pair.Value > 0)
            .Sum(pair =>
            {
                var profile = Profiles.First(item => item.Name == pair.Key);
                var moduleIncidents = incidents.Where(incident => Matches(profile, incident)).ToList();
                return DistinctLabels(moduleIncidents, IssueLabel).Count
                    + DistinctLabels(moduleIncidents, incident => incident.RcaPattern).Count;
            });
        var knowledgeAssetCount = knowledgeSections.Sum(section => section.Items.Count) + derivedKnowledgeAssets;
        var automationCount = Profiles.Count(profile => incidents.Any(incident => Matches(profile, incident)));
        var knownGapCount = knowledgeSections
            .Where(section => section.Key == "known-gaps")
            .Sum(section => section.Items.Count);
        var rcaHeatmap = BuildRcaHeatmap(incidents);
        var moduleCounts = Profiles.Select(profile => new SupportCountPointDto(
            profile.Name,
            incidents.Count(incident => Matches(profile, incident)))).ToList();
        var unmappedCount = incidents.Count(incident => !Profiles.Any(profile => Matches(profile, incident)));
        if (unmappedCount > 0)
            moduleCounts.Add(new SupportCountPointDto("Unmapped / other", unmappedCount));

        var topRca = TopLabel(incidents, incident => incident.RcaPattern);
        var topModule = moduleCounts.Where(point => point.Count > 0 && Profiles.Any(profile => profile.Name == point.Label))
            .OrderByDescending(point => point.Count)
            .FirstOrDefault();
        var topCandidate = topModule is null
            ? "No evidence yet"
            : Profiles.First(profile => profile.Name == topModule.Label).AutomationIdeas.FirstOrDefault() ?? "Review recurring patterns";

        return new SupportDashboardDto(
            incidents.Count,
            Profiles.Count(profile => incidents.Any(incident => Matches(profile, incident))),
            DistinctLabels(incidents, incident => incident.RcaPattern).Count,
            automationCount,
            knowledgeAssetCount,
            sectionCount == 0 ? 0 : Math.Round(documentedSectionCount * 100.0 / sectionCount, 1),
            knowledgeModules.Count(module => module.Sections.Count > 0 && module.Sections.All(section =>
                section.Status != "Not documented"
                || (moduleIncidentCounts.GetValueOrDefault(module.Name) > 0 && IsHistoricalSection(section.Key)))),
            knownGapCount,
            topRca,
            TopLabel(incidents, incident => incident.ResolutionCategory),
            TopLabel(incidents, incident => incident.BusinessCategory),
            topCandidate,
            moduleCounts,
            CountBy(incidents, incident => incident.BusinessCategory),
            CountBy(incidents, incident => incident.ResolutionCategory),
            rcaHeatmap,
            MonthlyCounts(incidents.Where(incident => Label(incident.RcaPattern) == topRca)),
            MonthlyCounts(incidents),
            DateTimeOffset.UtcNow);
    }

    public async Task<IReadOnlyList<SupportModuleDto>> GetModulesAsync(CancellationToken cancellationToken = default)
    {
        var incidents = await _repository.GetAllAsync(cancellationToken);
        var knowledgeModules = await _knowledgeRepository.GetAllAsync(cancellationToken);
        return Profiles.Select(profile =>
        {
            var moduleIncidents = incidents.Where(incident => Matches(profile, incident)).ToList();
            var knowledgeModule = knowledgeModules.FirstOrDefault(module => module.Name == profile.Name);
            var knowledgeAssetCount = (knowledgeModule?.Sections.Sum(section => section.Items.Count) ?? 0)
                + DistinctLabels(moduleIncidents, IssueLabel).Count
                + DistinctLabels(moduleIncidents, incident => incident.RcaPattern).Count;
            return new SupportModuleDto(
                profile.Name,
                moduleIncidents.Count,
                DistinctLabels(moduleIncidents, incident => incident.RcaPattern).Count,
                moduleIncidents.Count == 0 ? 0 : profile.AutomationIdeas.Length,
                knowledgeAssetCount,
                TopLabel(moduleIncidents, incident => incident.RcaPattern),
                TopLabel(moduleIncidents, incident => incident.ResolutionCategory),
                TopIssue(moduleIncidents),
                profile.Dependencies,
                profile.AutomationIdeas);
        }).ToArray();
    }

    public async Task<IReadOnlyList<SupportAutomationDto>> GetAutomationAsync(CancellationToken cancellationToken = default)
    {
        var incidents = await _repository.GetAllAsync(cancellationToken);
        var knowledgeModules = await _knowledgeRepository.GetAllAsync(cancellationToken);
        var opportunities = new List<SupportAutomationDto>();
        foreach (var profile in Profiles)
        {
            var moduleIncidents = incidents.Where(incident => Matches(profile, incident)).ToList();
            if (moduleIncidents.Count == 0)
                continue;

            var recurringIssue = TopIssue(moduleIncidents);
            var issueIncidents = moduleIncidents.Where(incident => IssueLabel(incident) == recurringIssue).ToList();
            var count = issueIncidents.Count;
            var resolution = TopLabel(moduleIncidents, incident => incident.ResolutionCategory);
            var opportunity = profile.AutomationIdeas.FirstOrDefault() ?? "Review recurring patterns with Support and L3";
            var businessImpact = knowledgeModules.FirstOrDefault(module => module.Name == profile.Name)?
                .Sections.FirstOrDefault(section => section.Key == "automation-opportunities")?
                .Items.FirstOrDefault(item => string.Equals(item.Title, opportunity, StringComparison.OrdinalIgnoreCase))?
                .BusinessValue;
            opportunities.Add(new SupportAutomationDto(
                profile.Name,
                recurringIssue,
                count,
                TopLabel(issueIncidents, incident => incident.RcaPattern),
                resolution == "No data" ? "Support activity needs review" : $"Common resolution: {resolution}",
                opportunity,
                string.IsNullOrWhiteSpace(businessImpact)
                    ? "Reduce repeated manual checks and improve support handoff consistency; validate with the owning team."
                    : businessImpact,
                count >= 25 ? "High" : count >= 10 ? "Medium" : "Low",
                "Proposed (not persisted)",
                "Rule-classified incident grouping; validate the issue and feasibility with Support and L3."));
        }

        return opportunities.OrderByDescending(opportunity => opportunity.IncidentCount).ToArray();
    }

    public async Task<SupportIncidentInsightsDto> GetIncidentInsightsAsync(
        string? module,
        DateTimeOffset? from,
        DateTimeOffset? to,
        string? businessCategory,
        string? resolutionCategory,
        CancellationToken cancellationToken = default)
    {
        var allIncidents = await _repository.GetAllAsync(cancellationToken);
        IEnumerable<Incident> filtered = allIncidents;
        var start = from?.DateTime.Date;
        var endExclusive = to?.DateTime.Date.AddDays(1);
        if (start.HasValue)
            filtered = filtered.Where(incident => incident.OpenedDate.Date >= start.Value);
        if (endExclusive.HasValue)
            filtered = filtered.Where(incident => incident.OpenedDate.Date < endExclusive.Value);
        if (!string.IsNullOrWhiteSpace(module))
            filtered = filtered.Where(incident => string.Equals(ModuleFor(incident), module.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(businessCategory))
            filtered = filtered.Where(incident => string.Equals(incident.BusinessCategory, businessCategory.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(resolutionCategory))
            filtered = filtered.Where(incident => string.Equals(incident.ResolutionCategory, resolutionCategory.Trim(), StringComparison.OrdinalIgnoreCase));

        var result = filtered.ToList();
        return new SupportIncidentInsightsDto(
            Summarize(result, IssueLabel),
            Summarize(result, incident => incident.RcaPattern),
            Summarize(result, incident => incident.ResolutionCategory),
            Summarize(result, incident => incident.ShortDescription),
            Profiles.Select(profile => profile.Name).ToArray(),
            DistinctLabels(allIncidents, incident => incident.BusinessCategory),
            DistinctLabels(allIncidents, incident => incident.ResolutionCategory));
    }

    public async Task<IReadOnlyList<SupportKnowledgeDto>> GetKnowledgeAsync(CancellationToken cancellationToken = default)
    {
        var incidents = await _repository.GetAllAsync(cancellationToken);
        var modules = await _knowledgeRepository.GetAllAsync(cancellationToken);
        return modules.Select(module =>
        {
            var profile = Profiles.FirstOrDefault(item => item.Name == module.Name);
            var moduleIncidents = profile is null
                ? new List<Incident>()
                : incidents.Where(incident => Matches(profile, incident)).ToList();
            var commonIncidents = Summarize(moduleIncidents, IssueLabel);
            var commonRca = Summarize(moduleIncidents, incident => incident.RcaPattern);
            var sections = module.Sections.OrderBy(section => section.DisplayOrder).Select(section =>
            {
                var items = section.Items.OrderBy(item => item.DisplayOrder)
                    .Select(item => new SupportKnowledgeItemDto(item.Title, item.Description, item.BusinessValue, item.DisplayOrder))
                    .ToArray();
                if (moduleIncidents.Count > 0 && section.Key == "common-incidents")
                    return new SupportKnowledgeSectionDto(section.Key, section.Title, "Historical data", section.DisplayOrder,
                        commonIncidents.Select((item, index) => new SupportKnowledgeItemDto(item.Label, $"{item.Occurrences} incidents in the loaded dataset.", string.Empty, index)).ToArray());
                if (moduleIncidents.Count > 0 && section.Key == "common-rca")
                    return new SupportKnowledgeSectionDto(section.Key, section.Title, "Historical data", section.DisplayOrder,
                        commonRca.Select((item, index) => new SupportKnowledgeItemDto(item.Label, $"{item.Occurrences} incidents in the loaded dataset.", string.Empty, index)).ToArray());
                return new SupportKnowledgeSectionDto(section.Key, section.Title, section.Status, section.DisplayOrder, items);
            }).ToArray();
            var sectionItems = sections.ToDictionary(section => section.Key, section => section.Items, StringComparer.OrdinalIgnoreCase);
            IReadOnlyList<string> Titles(string key) => sectionItems.TryGetValue(key, out var items)
                ? items.Select(item => item.Title).ToArray()
                : Array.Empty<string>();

            return new SupportKnowledgeDto(
                module.Name,
                module.Purpose,
                module.ArchitectureSummary,
                Titles("systems-involved"),
                Titles("dependencies"),
                Titles("business-functions"),
                Titles("source-of-record"),
                Titles("user-lifecycle-flow"),
                Titles("role-permission-flow"),
                Titles("documented-incident-patterns"),
                Titles("documented-rca-patterns"),
                Titles("known-gaps"),
                commonIncidents.Select(item => $"{item.Label} ({item.Occurrences})").ToArray(),
                commonRca.Select(item => $"{item.Label} ({item.Occurrences})").ToArray(),
                Titles("support-checks"),
                sectionItems.TryGetValue("automation-opportunities", out var automationItems)
                    ? automationItems.Select(item => new SupportKnowledgeAutomationDto(item.Title, item.Description, item.BusinessValue)).ToArray()
                    : Array.Empty<SupportKnowledgeAutomationDto>(),
                module.ExecutiveSummary,
                sections);
        }).ToArray();
    }

    public Task<IReadOnlyList<SupportChecklistDto>> GetChecklistsAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<SupportChecklistDto>>(Profiles.Select(profile => new SupportChecklistDto(
            profile.Name,
            profile.L1Checks,
            profile.L2Checks)).ToArray());

    public async Task<SupportInvestigationDto> InvestigateAsync(string description, CancellationToken cancellationToken = default)
    {
        var terms = Terms(description);
        var incidents = await _repository.GetAllAsync(cancellationToken);
        var knowledgeModules = await _knowledgeRepository.GetAllAsync(cancellationToken);
        var rankedProfiles = Profiles.Select(profile =>
        {
            var profileKnowledge = knowledgeModules.FirstOrDefault(module => module.Name == profile.Name);
            var corpus = string.Join(' ', new[]
            {
                profile.Name,
                string.Join(' ', profile.BusinessCategories),
                string.Join(' ', profile.Dependencies),
                string.Join(' ', profile.KnownChecks),
                string.Join(' ', profile.L1Checks),
                string.Join(' ', profile.L2Checks),
                profileKnowledge?.Purpose,
                profileKnowledge?.ArchitectureSummary,
                profileKnowledge is null ? string.Empty : string.Join(' ', profileKnowledge.Sections.SelectMany(section =>
                    section.Items.Select(item => string.Join(' ', item.Title, item.Description))))
            });
            var moduleIncidents = incidents.Where(incident => Matches(profile, incident)).ToList();
            var bestIncidentMatch = moduleIncidents
                .Select(incident => MatchCount(terms, IncidentText(incident)))
                .DefaultIfEmpty(0)
                .Max();
            var profileMatch = MatchCount(terms, corpus);
            return new RankedModule(profile, profileKnowledge, moduleIncidents, profileMatch, bestIncidentMatch,
                profileMatch * 2 + bestIncidentMatch * 3);
        }).OrderByDescending(item => item.Score).ToArray();

        var bestProfile = rankedProfiles.FirstOrDefault(item => item.Score > 0);
        var selectedProfile = bestProfile?.Profile;
        var selectedKnowledge = bestProfile?.Knowledge;
        var focusedIncidents = selectedProfile is not null
            ? bestProfile!.Incidents
            : incidents.Where(incident => MatchCount(terms, IncidentText(incident)) > 0).ToList();
        var matchedIncidents = focusedIncidents
            .Select(incident => new { Incident = incident, Score = MatchCount(terms, IncidentText(incident)) })
            .Where(item => item.Score > 0)
            .OrderByDescending(item => item.Score)
            .ToArray();
        var trendIncidents = matchedIncidents.Length > 0
            ? matchedIncidents.Select(item => item.Incident).ToList()
            : selectedProfile is not null ? focusedIncidents : new List<Incident>();

        var relatedKnowledge = References(selectedKnowledge, [
            "documented-incident-patterns", "documented-rca-patterns", "common-incidents", "common-rca",
            "resolution-patterns", "similar-incident-themes", "incident-trends", "dependencies", "source-of-record"
        ], terms);
        var runbooks = References(selectedKnowledge, ["existing-runbooks"], terms);
        var knownGaps = References(selectedKnowledge, ["known-gaps"], terms);
        var automation = References(selectedKnowledge, ["automation-opportunities", "repeated-investigations", "manual-activities"], terms);

        return new SupportInvestigationDto(
            selectedProfile?.Name ?? "Insufficient evidence",
            Confidence(bestProfile, terms.Count),
            BuildSimilarThemes(matchedIncidents.Select(item => item.Incident)),
            Summarize(trendIncidents, incident => incident.RcaPattern),
            Summarize(trendIncidents, incident => incident.ResolutionCategory),
            selectedProfile?.L1Checks ?? Array.Empty<string>(),
            selectedProfile?.L2Checks ?? Array.Empty<string>(),
            runbooks,
            relatedKnowledge,
            knownGaps,
            automation);
    }

    private static HashSet<string> Terms(string text)
    {
        var ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "about", "after", "again", "also", "because", "been", "before", "being", "between", "could",
            "does", "during", "from", "have", "into", "issue", "issues", "more", "most", "other", "should",
            "some", "than", "that", "their", "them", "then", "there", "these", "they", "thing", "this",
            "through", "under", "using", "very", "when", "where", "which", "while", "with", "would"
        };
        return Regex.Matches(text.ToLowerInvariant(), "[a-z0-9]{3,}")
            .Cast<Match>()
            .Select(match => match.Value)
            .Where(term => !ignored.Contains(term))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static int MatchCount(HashSet<string> terms, string text)
    {
        if (terms.Count == 0 || string.IsNullOrWhiteSpace(text)) return 0;
        var corpusTerms = Terms(text);
        return terms.Count(corpusTerms.Contains);
    }

    private static string IncidentText(Incident incident)
        => string.Join(' ', new[]
        {
            incident.ShortDescription,
            incident.BusinessCategory,
            incident.SimilarityCluster,
            incident.ResolutionCategory,
            incident.ResolutionNotes,
            incident.ClosureNotes,
            string.Join(' ', incident.WorkNotes.Select(note => note.Entry))
        });

    private static string Confidence(RankedModule? profile, int queryTermCount)
    {
        if (profile is null || queryTermCount == 0) return "None";
        var evidenceTerms = profile.ProfileMatch + profile.IncidentMatch;
        return evidenceTerms >= 5 ? "High" : evidenceTerms >= 3 ? "Moderate" : "Low";
    }

    private static IReadOnlyList<SupportInvestigationThemeDto> BuildSimilarThemes(IEnumerable<Incident> matchedIncidents)
        => matchedIncidents
            .GroupBy(incident => string.IsNullOrWhiteSpace(incident.SimilarityCluster)
                ? Label(incident.BusinessCategory)
                : Label(incident.SimilarityCluster), StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Key.Length > 0)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Take(6)
            .Select(group => new SupportInvestigationThemeDto(
                group.Key,
                group.Count(),
                group.OrderByDescending(incident => incident.OpenedDate)
                    .Take(3)
                    .Select(incident => $"{incident.IncidentNumber} - {incident.ShortDescription}")
                    .ToArray()))
            .ToArray();

    private static IReadOnlyList<SupportInvestigationReferenceDto> References(
        SupportModuleKnowledge? knowledge,
        IReadOnlyList<string> sectionKeys,
        HashSet<string> terms)
    {
        if (knowledge is null || terms.Count == 0) return Array.Empty<SupportInvestigationReferenceDto>();
        return knowledge.Sections
            .Where(section => sectionKeys.Contains(section.Key, StringComparer.OrdinalIgnoreCase))
            .SelectMany(section => section.Items.Select(item => new
            {
                Reference = new SupportInvestigationReferenceDto(item.Title, item.Description, section.Status),
                Score = MatchCount(terms, string.Join(' ', section.Title, item.Title, item.Description, item.BusinessValue))
            }))
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Reference.Title, StringComparer.OrdinalIgnoreCase)
            .Take(8)
            .Select(item => item.Reference)
            .ToArray();
    }

    private static bool Matches(ModuleProfile profile, Incident incident)
        => profile.BusinessCategories.Contains(Label(incident.BusinessCategory), StringComparer.OrdinalIgnoreCase);

    private static bool IsHistoricalSection(string key)
        => key is "common-incidents" or "common-rca";

    private static string ModuleFor(Incident incident)
        => Profiles.FirstOrDefault(profile => Matches(profile, incident))?.Name ?? "Unmapped";

    private static string TopIssue(IEnumerable<Incident> incidents) => TopLabel(incidents, IssueLabel);

    private static string IssueLabel(Incident incident)
        => string.IsNullOrWhiteSpace(incident.SimilarityCluster) ? Label(incident.ShortDescription) : Label(incident.SimilarityCluster);

    private static string TopLabel(IEnumerable<Incident> incidents, Func<Incident, string> selector)
        => incidents.Select(incident => Label(selector(incident)))
            .Where(value => value.Length > 0)
            .GroupBy(value => value, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.Key)
            .FirstOrDefault() ?? "No data";

    private static IReadOnlyList<SupportCountPointDto> CountBy(IEnumerable<Incident> incidents, Func<Incident, string> selector)
        => incidents.Select(incident => Label(selector(incident)))
            .Where(value => value.Length > 0)
            .GroupBy(value => value, StringComparer.OrdinalIgnoreCase)
            .Select(group => new SupportCountPointDto(group.Key, group.Count()))
            .OrderByDescending(point => point.Count)
            .ThenBy(point => point.Label, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    private static IReadOnlyList<SupportRcaHeatmapRowDto> BuildRcaHeatmap(IReadOnlyList<Incident> incidents)
        => incidents.Where(incident => !string.IsNullOrWhiteSpace(incident.RcaPattern))
            .GroupBy(incident => Label(incident.RcaPattern), StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Take(10)
            .Select(group => new SupportRcaHeatmapRowDto(
                group.Key,
                group.Count(),
                Profiles.ToDictionary(
                    profile => profile.Name,
                    profile => group.Count(incident => Matches(profile, incident)))))
            .ToArray();

    private static IReadOnlyList<SupportMonthlyPointDto> MonthlyCounts(IEnumerable<Incident> incidents)
        => incidents.GroupBy(incident => new DateTime(incident.OpenedDate.Year, incident.OpenedDate.Month, 1))
            .OrderBy(group => group.Key)
            .Select(group => new SupportMonthlyPointDto(group.Key.ToString("yyyy-MM", CultureInfo.InvariantCulture), group.Count()))
            .ToArray();

    private static IReadOnlyList<SupportTrendDto> Summarize(IEnumerable<Incident> incidents, Func<Incident, string> selector)
    {
        var rows = incidents.ToList();
        var months = rows.Select(incident => new DateTime(incident.OpenedDate.Year, incident.OpenedDate.Month, 1))
            .Distinct().OrderBy(month => month).ToArray();
        return rows.Select(incident => new { Incident = incident, Label = Label(selector(incident)) })
            .Where(item => item.Label.Length > 0)
            .GroupBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
            .Select(group => new SupportTrendDto(group.Key, group.Count(), TrendFor(group.Select(item => item.Incident), months)))
            .OrderByDescending(item => item.Occurrences)
            .ThenBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
            .Take(8)
            .ToArray();
    }

    private static string TrendFor(IEnumerable<Incident> incidents, IReadOnlyList<DateTime> months)
    {
        if (months.Count < 2)
            return "Insufficient history";
        var rows = incidents.ToList();
        var previous = rows.Count(incident => incident.OpenedDate.Year == months[^2].Year && incident.OpenedDate.Month == months[^2].Month);
        var current = rows.Count(incident => incident.OpenedDate.Year == months[^1].Year && incident.OpenedDate.Month == months[^1].Month);
        return current > previous ? "Rising" : current < previous ? "Falling" : "Stable";
    }

    private static IReadOnlyList<string> DistinctLabels(IEnumerable<Incident> incidents, Func<Incident, string> selector)
        => incidents.Select(incident => Label(selector(incident)))
            .Where(value => value.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    private static string Label(string? value) => value?.Trim() ?? string.Empty;
}
