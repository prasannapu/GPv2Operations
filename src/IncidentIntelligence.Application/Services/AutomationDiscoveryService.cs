using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Application.Analysis;
using IncidentIntelligence.Application.Models;
using IncidentIntelligence.Domain.Entities;

namespace IncidentIntelligence.Application.Services;

public class AutomationDiscoveryService : IAutomationDiscoveryService
{
    private const double BlendedHourlyRate = 75.0;

    private readonly IIncidentRepository _repository;
    private readonly IAnalysisCache _analysis;

    public AutomationDiscoveryService(IIncidentRepository repository, IAnalysisCache analysis)
    {
        _repository = repository;
        _analysis = analysis;
    }

    public async Task<AutomationPortfolioDto> GetPortfolioAsync(CancellationToken cancellationToken = default)
    {
        var incidents = await _repository.GetAllAsync(cancellationToken);
        return Build(incidents, _analysis.Get(incidents));
    }

    internal static AutomationPortfolioDto Build(IReadOnlyList<Incident> incidents, AnalysisResult analysis)
    {
        var months = IncidentAnalytics.MonthSpan(incidents);
        var opportunities = new List<AutomationOpportunityDto>();

        foreach (var candidate in analysis.Candidates)
        {
            var members = candidate.Cluster.Members.Select(i => incidents[i]).ToList();
            var category = members
                .GroupBy(i => i.BusinessCategory)
                .OrderByDescending(g => g.Count())
                .Select(g => g.Key)
                .FirstOrDefault() ?? "General Support";

            // Read the actual ticket text so the automation ideas are grounded in evidence.
            var memberTexts = members
                .Select(AutomationPlaybooks.EvidenceText)
                .ToList();
            var ideas = AutomationPlaybooks.Select(memberTexts);

            var weeks = Math.Clamp((100 - candidate.AutomationScore) / 8.0 + 2, 2, 14);

            var groundedIdeas = ideas
                .Select(i =>
                {
                    var g = PlatformKnowledge.For(i.Title);
                    return new AutomationIdeaDto
                    {
                        Title = i.Title,
                        Detail = i.Detail,
                        EvidenceCount = i.EvidenceCount,
                        Systems = g.Systems,
                        Integration = g.Integration,
                        Readiness = g.Readiness,
                        Tools = g.Tools,
                        Note = g.Note
                    };
                })
                .ToList();

            var tooling = groundedIdeas
                .SelectMany(i => i.Tools)
                .Distinct(StringComparer.Ordinal)
                .ToList();
            if (tooling.Count == 0)
                tooling = PlatformKnowledge.DocumentedTooling.ToList();

            opportunities.Add(new AutomationOpportunityDto
            {
                Key = candidate.Key,
                Title = candidate.Title,
                Category = category,
                Cluster = candidate.Cluster.Name,
                Frequency = candidate.Frequency,
                CommonManualSteps = candidate.CommonManualSteps,
                EstimatedHoursSavedPerMonth = candidate.EstimatedHoursSavedPerMonth,
                EstimatedCostSavedPerMonth = Math.Round(candidate.EstimatedHoursSavedPerMonth * BlendedHourlyRate, 0),
                AutomationScore = candidate.AutomationScore,
                Confidence = candidate.Confidence,
                Priority = candidate.Priority,
                BusinessImpact = candidate.BusinessImpact,
                EffortToAutomateWeeks = Math.Round(weeks, 0),
                RecommendedApproach = BuildApproach(candidate, category, ideas),
                SampleIncidents = candidate.SampleIncidents,
                RelatedTechnologies = tooling,
                DetectedFrom = $"\"{candidate.EvidencePhrase}\" recurring in {candidate.Frequency} incidents",
                AvgEffortHours = candidate.AvgEffortHours,
                ManualShare = candidate.ManualShare,
                WorkflowSimilarity = candidate.Cluster.Similarity,
                SpecificAutomations = groundedIdeas,
                PlatformReadiness = PlatformKnowledge.SummariseReadiness(groundedIdeas.Select(i => i.Readiness)),
                OpenQuestions = groundedIdeas
                    .Where(i => i.Readiness != PlatformKnowledge.Ready)
                    .Select(i => i.Note)
                    .Distinct(StringComparer.Ordinal)
                    .ToList()
            });
        }

        return new AutomationPortfolioDto
        {
            Opportunities = opportunities,
            TotalOpportunities = opportunities.Count,
            TotalHoursSavedPerMonth = Math.Round(opportunities.Sum(o => o.EstimatedHoursSavedPerMonth), 1),
            TotalCostSavedPerMonth = Math.Round(opportunities.Sum(o => o.EstimatedCostSavedPerMonth), 0),
            AverageAutomationScore = opportunities.Count == 0 ? 0 : Math.Round(opportunities.Average(o => o.AutomationScore), 0)
        };
    }

    private static string BuildApproach(
        AutomationCandidate candidate, string category, IReadOnlyList<AutomationIdea> ideas)
    {
        if (ideas.Count > 0)
        {
            var primary = ideas[0];
            var extra = ideas.Count > 1
                ? $" {ideas.Count - 1} further automation step(s) are listed below."
                : string.Empty;
            return $"{primary.Title}: {primary.Detail}{extra}";
        }

        var steps = candidate.CommonManualSteps.Count > 0
            ? string.Join(" -> ", candidate.CommonManualSteps)
            : "detect, validate, resolve";

        return $"Automate the recurring {category} workflow detected in {candidate.Frequency} incidents: " +
               $"{steps}. Route only exceptions to a human reviewer.";
    }
}
