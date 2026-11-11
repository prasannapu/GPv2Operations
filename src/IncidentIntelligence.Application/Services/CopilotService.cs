using System.Text;
using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Application.Analysis;
using IncidentIntelligence.Application.Models;
using IncidentIntelligence.Domain.Catalog;
using IncidentIntelligence.Domain.Entities;

namespace IncidentIntelligence.Application.Services;

public class CopilotService : ICopilotService
{
    private readonly IIncidentRepository _repository;
    private readonly IAnalysisCache _analysis;

    public CopilotService(IIncidentRepository repository, IAnalysisCache analysis)
    {
        _repository = repository;
        _analysis = analysis;
    }

    public async Task<CopilotResponseDto> AskAsync(CopilotRequest request, CancellationToken cancellationToken = default)
    {
        var incidents = await _repository.GetAllAsync(cancellationToken);
        var analysis = _analysis.Get(incidents);
        var portfolio = AutomationDiscoveryService.Build(incidents, analysis);
        var message = (request.Message ?? string.Empty).Trim();
        var q = message.ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(message))
            return Help();

        // Resolve a category mentioned anywhere in the question.
        var mentionedCategory = IncidentCatalog.BusinessCategories
            .Concat(incidents.Select(i => i.BusinessCategory).Distinct())
            .Distinct()
            .FirstOrDefault(c => q.Contains(c.ToLowerInvariant()));

        if (ContainsAny(q, "automation", "automate", "opportunit", "self-heal", "self heal"))
            return Automation(incidents, portfolio);

        if (ContainsAny(q, "executive summary", "exec summary", "board", "leadership", "summary for the"))
            return Executive(incidents, analysis, portfolio);

        if (ContainsAny(q, "roadmap", "plan", "wave", "initiative"))
            return Roadmap(incidents, analysis, portfolio);

        if (ContainsAny(q, "most effort", "consumes most", "highest volume", "biggest", "top category", "which category"))
            return TopCategory(incidents);

        if (ContainsAny(q, "trend", "month over month", "monthly", "over time"))
            return Trends(incidents);

        if (ContainsAny(q, "cluster", "similar", "group of incidents"))
            return Clusters(incidents);

        if (ContainsAny(q, "reopen", "critical", "quality"))
            return Quality(incidents);

        if (ContainsAny(q, "rca", "root cause", "recurring pattern", "pattern"))
            return Rca(incidents);

        if (ContainsAny(q, "migration", "migrat"))
            return Search(incidents, "migration", "migration-related incidents");

        if (ContainsAny(q, "login", "auth", "credential", "mfa"))
            return Search(incidents, "login", "login and authentication incidents");

        if (ContainsAny(q, "sync", "synchroniz", "identity"))
            return Search(incidents, "sync", "identity synchronization incidents");

        if (mentionedCategory is not null)
            return CategoryDeepDive(incidents, mentionedCategory);

        if (ContainsAny(q, "help", "what can you", "capabilit", "how do you"))
            return Help();

        return Fallback(incidents, message);
    }

    private static CopilotResponseDto Automation(IReadOnlyList<Incident> incidents, AutomationPortfolioDto portfolio)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"I analysed work notes, resolution notes and closure notes across {incidents.Count:N0} incidents. ");
        sb.AppendLine($"I found **{portfolio.TotalOpportunities} automation opportunities** worth approximately **{portfolio.TotalHoursSavedPerMonth:0} hours/month** (~${portfolio.TotalCostSavedPerMonth:N0}/month). ");
        sb.Append("The strongest candidates are:");
        sb.AppendLine();
        foreach (var o in portfolio.Opportunities.Take(4))
            sb.AppendLine($"\n- **{o.Title}** - score {o.AutomationScore:0}% ({o.Confidence} confidence), {o.Frequency} occurrences, ~{o.EstimatedHoursSavedPerMonth:0} hrs/month.");

        return new CopilotResponseDto
        {
            Intent = "automation",
            Reply = sb.ToString().Trim(),
            Metrics = new[]
            {
                new CopilotMetricDto { Label = "Opportunities", Value = portfolio.TotalOpportunities.ToString() },
                new CopilotMetricDto { Label = "Hours / month", Value = $"{portfolio.TotalHoursSavedPerMonth:0}" },
                new CopilotMetricDto { Label = "Avg score", Value = $"{portfolio.AverageAutomationScore:0}%" }
            },
            Tables = new[]
            {
                new CopilotTableDto
                {
                    Title = "Top automation opportunities",
                    Columns = new[] { "Opportunity", "Frequency", "Score", "Hrs/mo", "Priority" },
                    Rows = portfolio.Opportunities.Take(5)
                        .Select(o => (IReadOnlyList<string>)new[] { o.Title, o.Frequency.ToString(), $"{o.AutomationScore:0}%", $"{o.EstimatedHoursSavedPerMonth:0}", o.Priority })
                        .ToList()
                }
            },
            FollowUps = new[] { "Show the automation roadmap", "Which category consumes most effort?", "Generate executive summary" }
        };
    }

    private static CopilotResponseDto Executive(
        IReadOnlyList<Incident> incidents,
        AnalysisResult analysis,
        AutomationPortfolioDto portfolio)
    {
        var dashboard = DashboardService.Build(incidents, analysis, portfolio);
        var insights = ExecutiveInsightsService.Build(incidents, analysis, portfolio);
        var sb = new StringBuilder();
        sb.AppendLine("**Executive Summary**");
        sb.AppendLine();
        sb.AppendLine(dashboard.CeoSummary);
        sb.AppendLine();
        sb.AppendLine($"Operational health is **{insights.Health.Rating}** ({insights.Health.HealthScore}/100) with SLA attainment at {insights.Health.SlaAttainment:0}%.");

        return new CopilotResponseDto
        {
            Intent = "executive",
            Reply = sb.ToString().Trim(),
            Metrics = new[]
            {
                new CopilotMetricDto { Label = "Total incidents", Value = incidents.Count.ToString("N0") },
                new CopilotMetricDto { Label = "Health", Value = $"{insights.Health.HealthScore:0}/100" },
                new CopilotMetricDto { Label = "Reopen rate", Value = $"{insights.Health.ReopenRate:0.0}%" },
                new CopilotMetricDto { Label = "Recoverable hrs/mo", Value = $"{portfolio.TotalHoursSavedPerMonth:0}" }
            },
            FollowUps = new[] { "What are the top risk areas?", "Show the automation roadmap", "Summarize critical incidents" }
        };
    }

    private static CopilotResponseDto Roadmap(
        IReadOnlyList<Incident> incidents,
        AnalysisResult analysis,
        AutomationPortfolioDto portfolio)
    {
        var insights = ExecutiveInsightsService.Build(incidents, analysis, portfolio);
        var sb = new StringBuilder();
        sb.AppendLine($"Here is the proposed {insights.AutomationRoadmap.Count}-wave automation roadmap:");
        sb.AppendLine();
        foreach (var r in insights.AutomationRoadmap)
            sb.AppendLine($"\n- **{r.Phase}** ({r.Timeline}): {r.Title} - impact {r.Impact}, effort {r.Effort}, {r.Priority}, ~{r.EstimatedHoursSaved:0} hrs/month.");

        return new CopilotResponseDto
        {
            Intent = "roadmap",
            Reply = sb.ToString().Trim(),
            Tables = new[]
            {
                new CopilotTableDto
                {
                    Title = "Automation roadmap",
                    Columns = new[] { "Phase", "Timeline", "Initiative", "Impact", "Priority" },
                    Rows = insights.AutomationRoadmap
                        .Select(r => (IReadOnlyList<string>)new[] { r.Phase, r.Timeline, r.Title, r.Impact, r.Priority })
                        .ToList()
                }
            },
            FollowUps = new[] { "What are the top automation opportunities?", "Why are these priorities?", "Generate executive summary" }
        };
    }

    private static CopilotResponseDto TopCategory(IReadOnlyList<Incident> incidents)
    {
        var dist = IncidentAnalytics.CategoryDistribution(incidents);
        var top = dist.First();
        var sb = new StringBuilder();
        sb.AppendLine($"**{top.Category}** consumes the most support effort, with **{top.Count} incidents ({top.Percentage:0.0}%)** across the period.");
        sb.AppendLine();
        sb.AppendLine("Ranking by volume:");
        foreach (var d in dist.Take(5))
            sb.AppendLine($"\n- {d.Category} - {d.Count} incidents ({d.Percentage:0.0}%)");

        return new CopilotResponseDto
        {
            Intent = "top-category",
            Reply = sb.ToString().Trim(),
            Metrics = dist.Take(3).Select(d => new CopilotMetricDto { Label = d.Category, Value = $"{d.Count} ({d.Percentage:0}%)" }).ToArray(),
            Tables = new[]
            {
                new CopilotTableDto
                {
                    Title = "Incidents by business category",
                    Columns = new[] { "Category", "Incidents", "Share" },
                    Rows = dist.Select(d => (IReadOnlyList<string>)new[] { d.Category, d.Count.ToString(), $"{d.Percentage:0.0}%" }).ToList()
                }
            },
            FollowUps = new[] { $"Summarize {top.Category} incidents", "What are the top automation opportunities?", "Show monthly trend" }
        };
    }

    private static CopilotResponseDto Trends(IReadOnlyList<Incident> incidents)
    {
        var trend = IncidentAnalytics.MonthlyTrend(incidents);
        var sb = new StringBuilder();
        sb.AppendLine("Monthly incident trend:");
        sb.AppendLine();
        foreach (var t in trend)
            sb.AppendLine($"\n- {t.Month}: {t.Total} total, {t.Critical} critical, {t.Reopened} reopened");

        return new CopilotResponseDto
        {
            Intent = "trends",
            Reply = sb.ToString().Trim(),
            Tables = new[]
            {
                new CopilotTableDto
                {
                    Title = "Monthly trend",
                    Columns = new[] { "Month", "Total", "Critical", "Reopened" },
                    Rows = trend.Select(t => (IReadOnlyList<string>)new[] { t.Month, t.Total.ToString(), t.Critical.ToString(), t.Reopened.ToString() }).ToList()
                }
            },
            FollowUps = new[] { "Which category consumes most effort?", "Show critical incidents", "What are the top automation opportunities?" }
        };
    }

    private static CopilotResponseDto Clusters(IReadOnlyList<Incident> incidents)
    {
        var graph = ClusteringService.Build(incidents);
        var sb = new StringBuilder();
        sb.AppendLine($"I grouped the history into **{graph.Clusters.Count} similarity clusters**:");
        sb.AppendLine();
        foreach (var c in graph.Clusters)
            sb.AppendLine($"\n- **{c.Name}** - {c.Size} incidents, avg automation {c.AverageAutomationScore:0}%, dominant driver: {c.DominantRca}.");

        return new CopilotResponseDto
        {
            Intent = "clusters",
            Reply = sb.ToString().Trim(),
            Tables = new[]
            {
                new CopilotTableDto
                {
                    Title = "Similarity clusters",
                    Columns = new[] { "Cluster", "Size", "Automation", "Reopened" },
                    Rows = graph.Clusters.Select(c => (IReadOnlyList<string>)new[] { c.Name, c.Size.ToString(), $"{c.AverageAutomationScore:0}%", c.ReopenedCount.ToString() }).ToList()
                }
            },
            FollowUps = new[] { "Which cluster is the biggest risk?", "What are the top automation opportunities?", "Show migration incidents" }
        };
    }

    private static CopilotResponseDto Quality(IReadOnlyList<Incident> incidents)
    {
        var critical = incidents.Where(i => i.IsCritical).ToList();
        var reopened = incidents.Where(i => i.IsReopened).ToList();
        var sb = new StringBuilder();
        sb.AppendLine($"There are **{critical.Count} critical** and **{reopened.Count} reopened** incidents across the period.");
        sb.AppendLine();
        if (reopened.Count > 0)
        {
            var topReopenCat = reopened.GroupBy(i => i.BusinessCategory).OrderByDescending(g => g.Count()).First().Key;
            sb.Append($"Reopens are concentrated in **{topReopenCat}**, suggesting the initial fixes there do not fully hold.");
        }

        return new CopilotResponseDto
        {
            Intent = "quality",
            Reply = sb.ToString().Trim(),
            Metrics = new[]
            {
                new CopilotMetricDto { Label = "Critical", Value = critical.Count.ToString() },
                new CopilotMetricDto { Label = "Reopened", Value = reopened.Count.ToString() },
                new CopilotMetricDto { Label = "Reopen rate", Value = $"{reopened.Count * 100.0 / Math.Max(incidents.Count, 1):0.0}%" }
            },
            Tables = new[]
            {
                new CopilotTableDto
                {
                    Title = "Recent critical incidents",
                    Columns = new[] { "Incident", "Category", "Status" },
                    Rows = critical.OrderByDescending(i => i.OpenedDate).Take(5)
                        .Select(i => (IReadOnlyList<string>)new[] { i.IncidentNumber, i.BusinessCategory, i.Status.ToString() }).ToList()
                }
            },
            FollowUps = new[] { "Which category consumes most effort?", "Show the automation roadmap", "Summarize User Management incidents" }
        };
    }

    private static CopilotResponseDto Rca(IReadOnlyList<Incident> incidents)
    {
        var patterns = IncidentAnalytics.RcaPatterns(incidents).Take(5).ToList();
        var sb = new StringBuilder();
        sb.AppendLine("Most frequent root-cause patterns:");
        sb.AppendLine();
        foreach (var p in patterns)
            sb.AppendLine($"\n- {p.Pattern} - {p.Count} incidents ({p.Percentage:0.0}%)");

        return new CopilotResponseDto
        {
            Intent = "rca",
            Reply = sb.ToString().Trim(),
            Tables = new[]
            {
                new CopilotTableDto
                {
                    Title = "Top RCA patterns",
                    Columns = new[] { "Pattern", "Incidents", "Share" },
                    Rows = patterns.Select(p => (IReadOnlyList<string>)new[] { p.Pattern, p.Count.ToString(), $"{p.Percentage:0.0}%" }).ToList()
                }
            },
            FollowUps = new[] { "What are the top automation opportunities?", "Show the automation roadmap", "Generate executive summary" }
        };
    }

    private static CopilotResponseDto CategoryDeepDive(IReadOnlyList<Incident> incidents, string category)
    {
        var list = incidents.Where(i => i.BusinessCategory.Equals(category, StringComparison.OrdinalIgnoreCase)).ToList();
        if (list.Count == 0) return Fallback(incidents, category);

        var months = IncidentAnalytics.MonthSpan(incidents);
        var critical = list.Count(i => i.IsCritical);
        var reopened = list.Count(i => i.IsReopened);
        var autoHours = list.Where(i => i.AutomationScore >= 70).Sum(i => i.EffortHours) / months;
        var topRca = list.GroupBy(i => i.RcaPattern).OrderByDescending(g => g.Count()).First().Key;
        var topResolution = list.GroupBy(i => i.ResolutionCategory).OrderByDescending(g => g.Count()).First().Key;

        var sb = new StringBuilder();
        sb.AppendLine($"**{category}** summary ({list.Count} incidents, {list.Count * 100.0 / incidents.Count:0.0}% of total):");
        sb.AppendLine();
        sb.AppendLine($"- Critical: {critical} | Reopened: {reopened}");
        sb.AppendLine($"- Avg resolution: {list.Average(i => i.ResolutionHours):0.#} hours");
        sb.AppendLine($"- Most common resolution: {topResolution}");
        sb.AppendLine($"- Dominant root cause: {topRca}");
        sb.AppendLine($"- Automation potential: ~{autoHours:0} hrs/month recoverable");

        return new CopilotResponseDto
        {
            Intent = "category-summary",
            Reply = sb.ToString().Trim(),
            Metrics = new[]
            {
                new CopilotMetricDto { Label = "Incidents", Value = list.Count.ToString() },
                new CopilotMetricDto { Label = "Critical", Value = critical.ToString() },
                new CopilotMetricDto { Label = "Reopened", Value = reopened.ToString() },
                new CopilotMetricDto { Label = "Hrs/mo potential", Value = $"{autoHours:0}" }
            },
            Tables = new[]
            {
                new CopilotTableDto
                {
                    Title = $"Top {category} incidents",
                    Columns = new[] { "Incident", "Description", "Status" },
                    Rows = list.OrderByDescending(i => i.AutomationScore).Take(5)
                        .Select(i => (IReadOnlyList<string>)new[] { i.IncidentNumber, Trim(i.ShortDescription, 48), i.Status.ToString() }).ToList()
                }
            },
            FollowUps = new[] { "What are the top automation opportunities?", "Show monthly trend", "Generate executive summary" }
        };
    }

    private static CopilotResponseDto Search(IReadOnlyList<Incident> incidents, string term, string title)
    {
        var list = incidents
            .Where(i => (i.ShortDescription + " " + i.BusinessCategory + " " + i.ResolutionNotes + " " + i.SimilarityCluster)
                .ToLowerInvariant().Contains(term))
            .ToList();

        var sb = new StringBuilder();
        if (list.Count == 0)
        {
            sb.Append($"I could not find incidents matching \"{term}\".");
            return new CopilotResponseDto { Intent = "search", Reply = sb.ToString(), FollowUps = new[] { "What are the top automation opportunities?", "Show monthly trend" } };
        }

        sb.AppendLine($"I found **{list.Count} {title}**. ");
        sb.AppendLine($"Critical: {list.Count(i => i.IsCritical)} | Reopened: {list.Count(i => i.IsReopened)} | Avg automation score: {list.Average(i => i.AutomationScore):0}%.");
        sb.AppendLine();
        sb.AppendLine("Representative examples:");
        foreach (var i in list.OrderByDescending(x => x.AutomationScore).Take(5))
            sb.AppendLine($"\n- {i.IncidentNumber} - {Trim(i.ShortDescription, 60)} ({i.Status})");

        return new CopilotResponseDto
        {
            Intent = "search",
            Reply = sb.ToString().Trim(),
            Tables = new[]
            {
                new CopilotTableDto
                {
                    Title = $"Incidents matching \"{term}\"",
                    Columns = new[] { "Incident", "Description", "Automation" },
                    Rows = list.OrderByDescending(i => i.AutomationScore).Take(8)
                        .Select(i => (IReadOnlyList<string>)new[] { i.IncidentNumber, Trim(i.ShortDescription, 48), $"{i.AutomationScore:0}%" }).ToList()
                }
            },
            FollowUps = new[] { "Summarize these incidents", "What are the top automation opportunities?", "Show the automation roadmap" }
        };
    }

    private static CopilotResponseDto Help() => new()
    {
        Intent = "help",
        Reply = "I'm your Incident Intelligence Copilot. I can analyse incident history and answer questions like:\n\n" +
                "- What are the top automation opportunities?\n" +
                "- Summarize User Management incidents.\n" +
                "- Which category consumes most support effort?\n" +
                "- Generate executive summary.\n" +
                "- Show incidents related to migration.\n" +
                "- Show monthly trend / top patterns / clusters.",
        FollowUps = new[]
        {
            "What are the top automation opportunities?",
            "Generate executive summary",
            "Which category consumes most support effort?"
        }
    };

    private static CopilotResponseDto Fallback(IReadOnlyList<Incident> incidents, string message)
    {
        var top = IncidentAnalytics.CategoryDistribution(incidents).First();
        return new CopilotResponseDto
        {
            Intent = "fallback",
            Reply = $"I couldn't map \"{message}\" to a specific insight yet. Based on the full history, {top.Category} is currently the largest driver of demand ({top.Percentage:0.0}% of incidents).\n\n" +
                    "Try asking about automation opportunities, category summaries, trends, clusters, RCA patterns or the executive summary.",
            FollowUps = new[]
            {
                "What are the top automation opportunities?",
                "Which category consumes most support effort?",
                "Generate executive summary"
            }
        };
    }

    private static bool ContainsAny(string text, params string[] terms) => terms.Any(text.Contains);

    private static string Trim(string value, int max) => value.Length <= max ? value : value[..max] + "...";
}
