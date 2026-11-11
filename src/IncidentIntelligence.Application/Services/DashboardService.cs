using System.Globalization;
using System.Text;
using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Application.Analysis;
using IncidentIntelligence.Application.Models;
using IncidentIntelligence.Domain.Entities;

namespace IncidentIntelligence.Application.Services;

public class DashboardService : IDashboardService
{
    private readonly IIncidentRepository _repository;
    private readonly IAnalysisCache _analysis;

    public DashboardService(IIncidentRepository repository, IAnalysisCache analysis)
    {
        _repository = repository;
        _analysis = analysis;
    }

    public async Task<DashboardSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        var incidents = await _repository.GetAllAsync(cancellationToken);
        var analysis = _analysis.Get(incidents);
        var portfolio = AutomationDiscoveryService.Build(incidents, analysis);
        return Build(incidents, analysis, portfolio);
    }

    internal static DashboardSummaryDto Build(
        IReadOnlyList<Incident> incidents,
        AnalysisResult analysis,
        AutomationPortfolioDto portfolio)
    {
        var total = incidents.Count;
        if (total == 0) return new DashboardSummaryDto { GeneratedAt = DateTime.UtcNow };

        var critical = IncidentAnalytics.CriticalCount(incidents);
        var highPriority = IncidentAnalytics.HighPriorityCount(incidents);
        var activeUsers = IncidentAnalytics.ActiveUsers(incidents);
        var coverage = IncidentAnalytics.KnowledgeCoverage(analysis.WorkflowsCovered, total);
        var reopened = IncidentAnalytics.ReopenedCount(incidents);
        var (_, topCategory, topShare) = IncidentAnalytics.TopCategory(incidents);
        var months = IncidentAnalytics.MonthSpan(incidents);
        var avgResolution = IncidentAnalytics.AvgResolutionHours(incidents);

        var monthlyTrend = IncidentAnalytics.MonthlyTrend(incidents);
        var (trendPercent, trendLabel, trendTone) = VolumeTrend(incidents);

        var topPattern = analysis.Patterns.FirstOrDefault();
        var topCluster = analysis.Clusters.FirstOrDefault(c => c.EvidencePhrase == topPattern?.Text);
        var topIssue = topPattern is null ? "n/a" : TextTools.ToTitleCase(topPattern.Text);

        var savingsMonthly = portfolio.TotalHoursSavedPerMonth;
        var savingsQuarterly = Math.Round(savingsMonthly * 3, 0);
        var savingsQuarterlyCost = Math.Round(portfolio.TotalCostSavedPerMonth * 3, 0);

        var kpis = new List<KpiDto>
        {
            new()
            {
                Key = "total",
                Label = "Total Incidents",
                Value = total,
                DisplayValue = total.ToString("N0"),
                Subtitle = $"Across {months:0.#} months of imported history",
                Tone = "primary",
                Trend = trendTone
            },
            new()
            {
                Key = "automation",
                Label = "Automation Opportunities",
                Value = portfolio.TotalOpportunities,
                DisplayValue = portfolio.TotalOpportunities.ToString("N0"),
                Subtitle = $"Worth ~{savingsMonthly:0} hrs/month ({savingsQuarterly:0} hrs/quarter)",
                Delta = portfolio.AverageAutomationScore > 0 ? $"avg {portfolio.AverageAutomationScore:0}% score" : null,
                Tone = "success",
                Trend = "up"
            },
            new()
            {
                Key = "coverage",
                Label = "Knowledge Coverage",
                Value = coverage,
                DisplayValue = $"{coverage:0.#}%",
                Subtitle = $"{analysis.WorkflowsCovered:N0} of {total:N0} incidents match {analysis.Patterns.Count} known workflows",
                Tone = "accent",
                Trend = coverage >= 50 ? "up" : "flat"
            },
            new()
            {
                Key = "highpriority",
                Label = "High Priority Issues",
                Value = highPriority,
                DisplayValue = highPriority.ToString("N0"),
                Subtitle = $"{critical:N0} critical · {highPriority - critical:N0} high priority",
                Tone = "danger",
                Trend = highPriority > 0 ? "up" : "flat"
            },
            new()
            {
                Key = "activeusers",
                Label = "Active Users",
                Value = activeUsers,
                DisplayValue = activeUsers.ToString("N0"),
                Subtitle = "Distinct people who raised incidents in the period",
                Tone = "violet",
                Trend = "flat"
            }
        };

        var knowledgeGaps = portfolio.Opportunities
            .Where(o => !string.Equals(o.PlatformReadiness, "Ready", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(o => o.Frequency)
            .Take(5)
            .Select(o => new KnowledgeGapPoint
            {
                Topic = o.Title,
                Category = o.Category,
                Incidents = o.Frequency,
                Status = string.IsNullOrWhiteSpace(o.PlatformReadiness) ? "Needs validation" : o.PlatformReadiness,
                OpenQuestions = o.OpenQuestions.Count,
                Detail = o.OpenQuestions.Count > 0 ? o.OpenQuestions[0] : o.RecommendedApproach
            })
            .ToList();

        var highlights = BuildHighlights(incidents, analysis, portfolio, topCategory, topShare, avgResolution);

        return new DashboardSummaryDto
        {
            Kpis = kpis,
            MonthlyTrend = monthlyTrend,
            CategoryDistribution = IncidentAnalytics.CategoryDistribution(incidents),
            ResolutionBreakdown = IncidentAnalytics.ResolutionBreakdown(incidents),
            Heatmap = IncidentAnalytics.Heatmap(incidents),
            TopRcaPatterns = IncidentAnalytics.RcaPatterns(incidents).Take(6).ToList(),
            CeoSummary = BuildCeoSummary(incidents, analysis, portfolio, topCategory, topShare, avgResolution, months, critical, reopened),
            Highlights = highlights,
            GeneratedAt = DateTime.UtcNow,
            Source = "Imported ServiceNow history",
            MonthsCovered = months,
            AutomationOpportunities = portfolio.TotalOpportunities,
            TopRecurringIssue = topIssue,
            TopRecurringIssueCount = topPattern?.DocumentFrequency ?? 0,
            TopRecurringIssueSimilarity = topCluster?.Similarity ?? 0,
            SavingsMonthlyHours = savingsMonthly,
            SavingsQuarterlyHours = savingsQuarterly,
            SavingsQuarterlyCost = savingsQuarterlyCost,
            VolumeTrendPercent = Math.Round(trendPercent, 1),
            VolumeTrendLabel = trendLabel,
            TopBusinessCategory = topCategory,
            TopBusinessCategoryShare = Math.Round(topShare, 1),
            KnowledgeCoverage = coverage,
            WorkflowsCovered = analysis.WorkflowsCovered,
            PatternCount = analysis.Patterns.Count,
            HighPriorityCount = highPriority,
            ActiveUsers = activeUsers,
            KnowledgeGaps = knowledgeGaps
        };
    }

    private static (double percent, string label, string tone) VolumeTrend(IReadOnlyList<Incident> incidents)
    {
        var buckets = incidents
            .GroupBy(i => new DateTime(i.OpenedDate.Year, i.OpenedDate.Month, 1))
            .OrderBy(g => g.Key)
            .Select(g => (Month: g.Key, Count: g.Count()))
            .ToList();

        var currentMonth = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
        if (buckets.Count >= 2 && buckets[^1].Month == currentMonth)
            buckets.RemoveAt(buckets.Count - 1);

        if (buckets.Count < 2) return (0, "No prior month", "flat");

        var previous = buckets[^2].Count;
        var latest = buckets[^1].Count;
        if (previous == 0) return (0, "Flat vs prior month", "flat");

        var percent = (latest - previous) * 100.0 / previous;
        var label = string.Format(CultureInfo.InvariantCulture, "{0}{1:0.#}%",
            percent > 0 ? "+" : "", percent);
        return (percent, label, "flat");
    }

    private static IReadOnlyList<string> BuildHighlights(
        IReadOnlyList<Incident> incidents,
        AnalysisResult analysis,
        AutomationPortfolioDto portfolio,
        string topCategory,
        double topShare,
        double avgResolution)
    {
        var months = IncidentAnalytics.MonthSpan(incidents);
        var top3Patterns = analysis.Patterns.Take(3).Sum(p => p.DocumentFrequency);
        var top3Share = top3Patterns * 100.0 / incidents.Count;
        var coverage = analysis.WorkflowsCovered * 100.0 / incidents.Count;

        var highlights = new List<string>
        {
            $"{topShare:0.#}% of tickets originate from {topCategory} workflows.",
            $"The top 3 recurring phrases appear in {top3Share:0.#}% of all incidents.",
            $"{portfolio.TotalOpportunities} automation opportunities detected, worth ~{portfolio.TotalHoursSavedPerMonth:0} hrs/month.",
            $"Average resolution time is {avgResolution:0.#} hours across the period."
        };

        if (portfolio.Opportunities.Count > 0)
        {
            var top = portfolio.Opportunities[0];
            highlights.Insert(2,
                $"Strongest candidate: \"{top.Title}\" ({top.Frequency} incidents, {top.AutomationScore:0}% score).");
        }

        highlights.Add($"{coverage:0.#}% of incidents belong to a detected recurring workflow ({analysis.Patterns.Count} patterns).");
        return highlights;
    }

    private static string BuildCeoSummary(
        IReadOnlyList<Incident> incidents,
        AnalysisResult analysis,
        AutomationPortfolioDto portfolio,
        string topCategory,
        double topShare,
        double avgResolution,
        double months,
        int critical,
        int reopened)
    {
        var patterns = IncidentAnalytics.RcaPatterns(incidents);
        var top3Share = patterns.Take(3).Sum(p => p.Percentage);
        var topOpportunities = portfolio.Opportunities.Take(3).ToList();
        var quarterlyHours = portfolio.TotalHoursSavedPerMonth * 3;
        var coverage = analysis.WorkflowsCovered * 100.0 / incidents.Count;
        var reopenShare = reopened * 100.0 / incidents.Count;

        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture,
            $"Analysis of {months:0.#} months of incident history ({incidents.Count:N0} tickets) shows {topShare:0.#}% of support demand originates from {topCategory} and adjacent workflows. ");
        sb.Append(CultureInfo.InvariantCulture,
            $"Three repetitive root-cause patterns account for {top3Share:0.#}% of support effort and are strong automation candidates. ");
        sb.Append(CultureInfo.InvariantCulture,
            $"{coverage:0.#}% of incidents match one of the {analysis.Patterns.Count} recurring workflows we mined from work notes and closures, " +
            $"unlocking {portfolio.TotalOpportunities} automation opportunities worth roughly {portfolio.TotalHoursSavedPerMonth:0} hours per month " +
            $"({quarterlyHours:0} hours per quarter). ");

        if (topOpportunities.Count > 0)
        {
            var names = string.Join(", ", topOpportunities.Select(o => $"\"{o.Title}\""));
            sb.Append(CultureInfo.InvariantCulture,
                $"The strongest opportunities are {names}. ");
        }

        if (critical > 0 || reopened > 0)
        {
            sb.Append(CultureInfo.InvariantCulture,
                $"{critical:N0} critical incidents and a {reopenShare:0.#}% reopen rate mean stabilising these flows should be the first strategic priority. ");
        }

        sb.Append(topOpportunities.Count > 0
            ? $"Recommendation: fund a three-wave automation program starting with \"{topOpportunities[0].Title}\", which alone represents about {topOpportunities[0].EstimatedHoursSavedPerMonth:0} recoverable hours per month."
            : "Recommendation: continue baselining history before funding automation.");
        return sb.ToString();
    }
}
