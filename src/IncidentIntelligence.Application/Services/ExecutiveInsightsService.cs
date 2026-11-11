using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Application.Analysis;
using IncidentIntelligence.Application.Models;
using IncidentIntelligence.Domain.Entities;

namespace IncidentIntelligence.Application.Services;

public class ExecutiveInsightsService : IExecutiveInsightsService
{
    private readonly IIncidentRepository _repository;
    private readonly IAnalysisCache _analysis;

    public ExecutiveInsightsService(IIncidentRepository repository, IAnalysisCache analysis)
    {
        _repository = repository;
        _analysis = analysis;
    }

    public async Task<ExecutiveInsightsDto> GetInsightsAsync(CancellationToken cancellationToken = default)
    {
        var incidents = await _repository.GetAllAsync(cancellationToken);
        var analysis = _analysis.Get(incidents);
        var portfolio = AutomationDiscoveryService.Build(incidents, analysis);
        return Build(incidents, analysis, portfolio);
    }

    internal static ExecutiveInsightsDto Build(
        IReadOnlyList<Incident> incidents,
        AnalysisResult analysis,
        AutomationPortfolioDto portfolio)
    {
        if (incidents.Count == 0)
            return new ExecutiveInsightsDto();

        var total = incidents.Count;
        var critical = IncidentAnalytics.CriticalCount(incidents);
        var reopened = IncidentAnalytics.ReopenedCount(incidents);
        var avgResolution = IncidentAnalytics.AvgResolutionHours(incidents);

        var criticalRate = critical * 100.0 / total;
        var reopenRate = reopened * 100.0 / total;
        var slaAttainment = Math.Round(incidents.Count(i => i.ResolutionHours <= 24) * 100.0 / total, 1);

        var healthScore = Math.Round(
            Math.Clamp(100 - (criticalRate * 0.6) - (reopenRate * 1.2) - Math.Max(0, avgResolution - 12) * 0.8, 25, 98), 0);

        var trend = IncidentAnalytics.MonthlyTrend(incidents);
        var monthOverMonth = new List<MetricDelta>();
        if (trend.Count >= 2)
        {
            var current = trend[^1];
            var previous = trend[^2];
            monthOverMonth.Add(Delta("Incident Volume", current.Total, previous.Total));
            monthOverMonth.Add(Delta("Critical Incidents", current.Critical, previous.Critical));
            monthOverMonth.Add(Delta("Reopened", current.Reopened, previous.Reopened));
        }

        var rating = healthScore switch
        {
            >= 85 => "Healthy",
            >= 70 => "Watch",
            >= 55 => "At Risk",
            _ => "Critical"
        };

        var topCategory = incidents
            .GroupBy(i => i.BusinessCategory)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)
            .FirstOrDefault() ?? "the leading service area";
        var topPattern = analysis.Patterns.FirstOrDefault();

        var health = new OperationalHealthDto
        {
            HealthScore = healthScore,
            Rating = rating,
            Narrative = $"Operational health is rated {rating} ({healthScore}/100). " +
                        $"Reopen rate sits at {reopenRate:0.0}% and critical incidents represent {criticalRate:0.0}% of volume, " +
                        $"with average resolution at {avgResolution:0.#} hours. " +
                        (healthScore < 75
                            ? $"{topCategory} is the largest driver of demand and should be stabilised first."
                            : "Service stability is trending positively; continue investing in automation to protect the gains."),
            AvgResolutionHours = avgResolution,
            ReopenRate = Math.Round(reopenRate, 1),
            CriticalRate = Math.Round(criticalRate, 1),
            SlaAttainment = slaAttainment,
            MonthOverMonth = monthOverMonth,
            TopPattern = topPattern is null ? string.Empty : $"{topPattern.Text} ({topPattern.DocumentFrequency} incidents)",
            PatternCount = analysis.Patterns.Count,
            WorkflowCoverage = incidents.Count == 0 ? 0 : Math.Round(analysis.WorkflowsCovered * 100.0 / incidents.Count, 1)
        };

        var recurring = incidents
            .Where(i => !string.IsNullOrWhiteSpace(i.RcaPattern))
            .GroupBy(i => i.RcaPattern)
            .Select(g =>
            {
                var list = g.ToList();
                return new RecurringIncidentDto
                {
                    Pattern = g.Key,
                    Category = list.GroupBy(i => i.BusinessCategory).OrderByDescending(x => x.Count()).First().Key,
                    Occurrences = list.Count,
                    AutomationScore = Math.Round(list.Average(i => i.AutomationScore), 0),
                    Trend = TrendFor(list)
                };
            })
            .OrderByDescending(r => r.Occurrences)
            .Take(6)
            .ToList();

        var riskAreas = incidents
            .GroupBy(i => i.BusinessCategory)
            .Select(g =>
            {
                var list = g.ToList();
                var cRate = list.Count(i => i.IsCritical) * 100.0 / list.Count;
                var rRate = list.Count(i => i.IsReopened) * 100.0 / list.Count;
                var score = Math.Round(Math.Clamp(cRate * 1.2 + rRate * 1.5 + list.Count * 100.0 / total * 0.6, 0, 100), 0);
                var risk = score >= 60 ? "High" : score >= 35 ? "Medium" : "Low";
                return new RiskAreaDto
                {
                    Area = g.Key,
                    Risk = risk,
                    Score = score,
                    Rationale = $"{list.Count} incidents, {cRate:0.0}% critical, {rRate:0.0}% reopened."
                };
            })
            .OrderByDescending(r => r.Score)
            .Take(6)
            .ToList();

        var roadmap = new List<RoadmapItemDto>();
        var ordered = portfolio.Opportunities.OrderByDescending(o => o.AutomationScore).ToList();
        var phases = new[] { ("Wave 1", "0-8 weeks"), ("Wave 2", "2-5 months"), ("Wave 3", "5-9 months"), ("Wave 4", "9-12 months") };
        for (var i = 0; i < ordered.Count && i < phases.Length; i++)
        {
            var o = ordered[i];
            roadmap.Add(new RoadmapItemDto
            {
                Phase = phases[i].Item1,
                Timeline = phases[i].Item2,
                Title = o.Title,
                Impact = o.AutomationScore >= 85 ? "High" : o.AutomationScore >= 75 ? "Medium" : "Low",
                Effort = o.EffortToAutomateWeeks <= 4 ? "Low" : o.EffortToAutomateWeeks <= 8 ? "Medium" : "High",
                Priority = o.Priority,
                EstimatedHoursSaved = o.EstimatedHoursSavedPerMonth,
                Deliverables = new[]
                {
                    $"Automate {o.Frequency} recurring incidents in \"{o.Cluster}\"",
                    $"Reuse across {o.Category} workflow",
                    $"Target {o.EstimatedHoursSavedPerMonth:0} hrs/month saved"
                }
            });
        }

        var strategyCards = BuildStrategyCards(incidents, health, riskAreas, portfolio);

        return new ExecutiveInsightsDto
        {
            Health = health,
            TopRecurringIncidents = recurring,
            TopRiskAreas = riskAreas,
            AutomationRoadmap = roadmap,
            StrategyCards = strategyCards,
            GeneratedAt = DateTime.UtcNow
        };
    }

    private static IReadOnlyList<StrategyCardDto> BuildStrategyCards(
        IReadOnlyList<Incident> incidents,
        OperationalHealthDto health,
        IReadOnlyList<RiskAreaDto> risks,
        AutomationPortfolioDto portfolio)
    {
        var cards = new List<StrategyCardDto>();
        var topOpps = portfolio.Opportunities.Take(4).ToList();

        foreach (var o in topOpps)
        {
            cards.Add(new StrategyCardDto
            {
                Title = o.Title,
                Category = o.Category,
                Impact = o.AutomationScore >= 85 ? "High" : "Medium",
                Effort = o.EffortToAutomateWeeks <= 4 ? "Low" : "Medium",
                Priority = o.Priority,
                Summary = $"Detected in {o.Frequency} incidents. Automating the {o.CommonManualSteps.Count}-step manual flow removes the most repetitive effort in this workflow.",
                Actions = o.CommonManualSteps.Take(3).ToList(),
                EstimatedHoursSaved = o.EstimatedHoursSavedPerMonth,
                Confidence = o.AutomationScore
            });
        }

        var topRisk = risks.FirstOrDefault();
        if (topRisk is not null)
        {
            cards.Add(new StrategyCardDto
            {
                Title = $"Stabilise {topRisk.Area}",
                Category = "Risk Mitigation",
                Impact = "High",
                Effort = "Medium",
                Priority = "P1",
                Summary = topRisk.Rationale + " This area carries the highest operational risk exposure across the period.",
                Actions = new[]
                {
                    "Instrument proactive monitoring and alerting",
                    "Introduce preventive validation checks",
                    "Establish a dedicated incident-reduction workstream"
                },
                EstimatedHoursSaved = Math.Round(portfolio.TotalHoursSavedPerMonth * 0.2, 0),
                Confidence = 88
            });
        }

        cards.Add(new StrategyCardDto
        {
            Title = health.HealthScore < 75 ? "Reduce Reopen Rate" : "Protect Service Stability",
            Category = "Quality",
            Impact = health.HealthScore < 75 ? "High" : "Medium",
            Effort = "Low",
            Priority = health.HealthScore < 75 ? "P1" : "P2",
            Summary = $"Reopen rate is {health.ReopenRate:0.0}%. Enforcing verified-resolution checks and knowledge-base updates at closure will reduce repeat contacts.",
            Actions = new[]
            {
                "Mandate verified-resolution checklists at closure",
                "Auto-link similar incidents for faster RCA",
                "Track reopen rate as a team KPI"
            },
            EstimatedHoursSaved = Math.Round(portfolio.TotalHoursSavedPerMonth * 0.15, 0),
            Confidence = 82
        });

        return cards;
    }

    private static MetricDelta Delta(string label, double current, double previous)
    {
        var change = previous == 0 ? 0 : Math.Round((current - previous) * 100.0 / previous, 1);
        return new MetricDelta
        {
            Label = label,
            CurrentValue = current,
            PreviousValue = previous,
            ChangePercent = change,
            Direction = change > 2 ? "up" : change < -2 ? "down" : "flat"
        };
    }

    private static string TrendFor(IReadOnlyList<Incident> list)
    {
        var byMonth = list.GroupBy(i => new DateTime(i.OpenedDate.Year, i.OpenedDate.Month, 1)).OrderBy(g => g.Key).ToList();
        if (byMonth.Count < 2) return "stable";
        var first = byMonth.First().Count();
        var last = byMonth.Last().Count();
        if (last > first * 1.2) return "rising";
        if (last < first * 0.8) return "falling";
        return "stable";
    }
}
