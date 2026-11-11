using IncidentIntelligence.Application.Models;
using IncidentIntelligence.Application.Services;
using IncidentIntelligence.Domain.Entities;
using IncidentIntelligence.Domain.Enums;

namespace IncidentIntelligence.Application.Analysis;

/// <summary>A similarity cluster detected in the imported history.</summary>
public sealed class WorkflowCluster
{
    public int Id { get; init; }
    public string Name { get; set; } = string.Empty;
    public string Kind { get; init; } = "workflow";
    public string EvidencePhrase { get; init; } = string.Empty;
    public List<int> Members { get; } = new();
    public double Similarity { get; set; }
}

/// <summary>An automation opportunity derived from a detected recurring workflow.</summary>
public sealed class AutomationCandidate
{
    public required string Key { get; init; }
    public required string Title { get; init; }
    public required string EvidencePhrase { get; init; }
    public required WorkflowCluster Cluster { get; init; }
    public int Frequency { get; init; }
    public double AutomationScore { get; init; }
    public string BusinessImpact { get; init; } = "Medium";
    public string Confidence { get; init; } = "Medium";
    public string Priority { get; init; } = "P3";
    public double EstimatedHoursSavedPerMonth { get; init; }
    public double AvgEffortHours { get; init; }
    public double ManualShare { get; init; }
    public IReadOnlyList<string> CommonManualSteps { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> SampleIncidents { get; init; } = Array.Empty<string>();
}

public sealed class AnalysisResult
{
    public IReadOnlyList<WorkflowCluster> Clusters { get; init; } = Array.Empty<WorkflowCluster>();
    public IReadOnlyList<AutomationCandidate> Candidates { get; init; } = Array.Empty<AutomationCandidate>();
    public IReadOnlyList<MinedPhrase> Patterns { get; init; } = Array.Empty<MinedPhrase>();
    public MiningResult Mining { get; init; } = new();
    public double ClassificationConfidence { get; init; }
    public int IncidentsWithWorkNotes { get; init; }
    public int WorkNoteEntries { get; init; }
    public int IncidentsWithClosureNotes { get; init; }
    public int WorkflowsCovered { get; init; }
    public int ResolutionCategories { get; init; }
    public int CauseThemes { get; init; }
    public int BoilerplateRemoved { get; init; }
    public int PatternsBeforeDedup { get; init; }
}

/// <summary>
/// The single analysis pipeline that turns raw imported incidents into categories, clusters,
/// root causes, automation candidates and the transparent stage metrics shown in the UI.
/// Every number it produces is computed from the imported rows - nothing is pre-baked.
/// </summary>
internal static class IncidentAnalysisEngine
{
    private const double BlendedHourlyRate = 75.0;

    public static AnalysisResult Analyze(IReadOnlyList<Incident> incidents)
    {
        if (incidents.Count == 0)
            return new AnalysisResult();

        var documents = new string[incidents.Count];
        var confidences = new double[incidents.Count];
        var withWorkNotes = 0;
        var noteEntries = 0;
        var withClosure = 0;

        for (var i = 0; i < incidents.Count; i++)
        {
            var incident = incidents[i];

            var workNoteText = string.Join('\n', incident.WorkNotes.Select(n => n.Entry));
            documents[i] = string.Join('\n', new[]
            {
                incident.ShortDescription,
                incident.ResolutionNotes,
                incident.ClosureNotes,
                workNoteText
            });

            var category = BusinessTaxonomy.Classify(incident.ShortDescription, incident.ClosureNotes, workNoteText);
            incident.BusinessCategory = category.Category;
            confidences[i] = category.Confidence;

            incident.ResolutionCategory = ResolutionTaxonomy.Classify(
                incident.ClosureNotes, workNoteText, incident.Status.ToString());

            var cause = CauseTaxonomy.Classify(incident.ClosureNotes, workNoteText, incident.ShortDescription);
            incident.RcaPattern = cause.Category;

            if (incident.ClosedDate.HasValue && incident.ResolutionHours <= 0)
            {
                incident.ResolutionHours = Math.Round(Math.Max(
                    0.1, (incident.ClosedDate.Value - incident.OpenedDate).TotalHours), 1);
            }

            incident.IsCritical = incident.Priority == IncidentPriority.Critical;
            noteEntries += incident.WorkNotes.Count;
            if (incident.WorkNotes.Count > 0) withWorkNotes++;
            if (!string.IsNullOrWhiteSpace(incident.ClosureNotes)) withClosure++;

            incident.EffortHours = EstimateEffort(incident);
        }

        var minDocuments = Math.Max(10, (int)Math.Ceiling(incidents.Count * 0.015));
        var mining = PhraseMiner.Mine(documents, minDocuments);
        var patterns = mining.Phrases;

        // ---- cluster assignment -------------------------------------------------
        var categoryOrder = incidents
            .Select(i => i.BusinessCategory)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(c => c, StringComparer.Ordinal)
            .ToList();

        var clusters = new List<WorkflowCluster>();
        var clusterByPhrase = new Dictionary<string, WorkflowCluster>(StringComparer.Ordinal);
        var clusterByCategory = new Dictionary<string, WorkflowCluster>(StringComparer.Ordinal);

        for (var i = 0; i < patterns.Count; i++)
        {
            var cluster = new WorkflowCluster
            {
                Id = i + 1,
                Name = TextTools.ToTitleCase(patterns[i].Text),
                Kind = "workflow",
                EvidencePhrase = patterns[i].Text
            };
            clusters.Add(cluster);
            clusterByPhrase[patterns[i].Text] = cluster;
        }

        for (var i = 0; i < categoryOrder.Count; i++)
        {
            var cluster = new WorkflowCluster
            {
                Id = 1000 + i,
                Name = $"{categoryOrder[i]} (ad-hoc handling)",
                Kind = "category"
            };
            clusters.Add(cluster);
            clusterByCategory[categoryOrder[i]] = cluster;
        }

        var covered = 0;
        for (var i = 0; i < incidents.Count; i++)
        {
            var match = PhraseMiner.BestMatch(patterns, i);
            WorkflowCluster cluster;
            if (match is not null)
            {
                cluster = clusterByPhrase[match.Text];
                covered++;
            }
            else
            {
                cluster = clusterByCategory[incidents[i].BusinessCategory];
            }

            cluster.Members.Add(i);
            incidents[i].ClusterId = cluster.Id;
            incidents[i].SimilarityCluster = cluster.Name;
        }

        // ---- human-readable cluster names -------------------------------------
        // Anchor each mined workflow on its dominant business category so the UI never
        // shows raw work-note fragments such as "First Follow" or "Let Know".
        foreach (var cluster in clusters.Where(c => c.Kind == "workflow" && c.Members.Count > 0))
        {
            var memberSet = cluster.Members.ToHashSet();
            var dominant = incidents
                .Where((_, index) => memberSet.Contains(index))
                .GroupBy(x => x.BusinessCategory)
                .OrderByDescending(g => g.Count())
                .Select(g => g.Key)
                .FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(dominant) &&
                !cluster.Name.StartsWith(dominant, StringComparison.Ordinal))
            {
                cluster.Name = $"{dominant}: {cluster.Name}";
            }
        }

        var nameById = clusters.ToDictionary(c => c.Id, c => c.Name);
        foreach (var incident in incidents)
        {
            if (nameById.TryGetValue(incident.ClusterId, out var resolved))
                incident.SimilarityCluster = resolved;
        }

        // ---- real similarity + scoring ----------------------------------------
        var vectors = documents.Select(BuildVector).ToList();
        foreach (var cluster in clusters.Where(c => c.Members.Count > 0))
            cluster.Similarity = Math.Round(Cohesion(cluster.Members, vectors), 1);

        var months = MonthSpan(incidents);
        foreach (var cluster in clusters)
        {
            foreach (var index in cluster.Members)
            {
                var incident = incidents[index];
                incident.AutomationScore = Math.Round(ScoreIncident(incident, cluster, months), 1);
            }
        }

        // ---- automation candidates (by business category) ---------------------
        // Opportunities are anchored on the business category so they read as real work
        // ("Facility & Badge Access - 430 tickets") rather than fragile text fragments.
        // The mined phrases stay attached as supporting evidence.
        var categoryIndices = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        for (var i = 0; i < incidents.Count; i++)
        {
            var category = incidents[i].BusinessCategory;
            if (!categoryIndices.TryGetValue(category, out var list))
            {
                list = new List<int>();
                categoryIndices[category] = list;
            }
            list.Add(i);
        }

        var candidates = new List<AutomationCandidate>();
        foreach (var category in categoryOrder)
        {
            var memberIndices = categoryIndices[category];
            if (memberIndices.Count < 8) continue;

            var members = memberIndices.Select(i => incidents[i]).ToList();
            var frequency = members.Count;
            var avgEffort = members.Average(m => m.EffortHours);
            var manualShare = members.Count(m => !IsEngineeringFix(m)) / (double)frequency;
            var perMonth = frequency / months;
            var similarity = Math.Round(Cohesion(memberIndices, vectors), 1);

            var score = Math.Round(Math.Clamp(
                (similarity * 0.35)
                + (Math.Min(1, frequency / 60.0) * 100 * 0.25)
                + (manualShare * 100 * 0.2)
                + (Math.Min(1, avgEffort / 2.5) * 100 * 0.2),
                40, 97), 0);

            var recovery = 0.4 + 0.5 * (similarity / 100.0);
            var hoursPerMonth = Math.Round(perMonth * avgEffort * recovery, 1);

            var criticalRate = members.Count(m => m.IsCritical) * 100.0 / frequency;
            var impact = frequency >= 40 || criticalRate >= 10 ? "High"
                : frequency >= 20 ? "Medium" : "Low";

            var confidenceValue = 0.5 * Math.Min(1, frequency / 80.0) + 0.5 * (similarity / 100.0);
            var confidence = confidenceValue >= 0.8 ? "Very High"
                : confidenceValue >= 0.65 ? "High"
                : confidenceValue >= 0.5 ? "Medium" : "Low";

            var steps = PhraseMiner.CommonPhrases(
                documents, memberIndices, Math.Max(2, (int)Math.Ceiling(frequency * 0.12)), 4);

            // Most representative mined phrase inside this category, kept as evidence.
            MinedPhrase? evidence = null;
            var bestOverlap = 0;
            foreach (var pattern in patterns)
            {
                var overlap = pattern.Documents.Count(memberIndices.Contains);
                if (overlap > bestOverlap)
                {
                    bestOverlap = overlap;
                    evidence = pattern;
                }
            }

            var samples = members
                .OrderByDescending(m => m.AutomationScore)
                .Take(5)
                .Select(m => m.IncidentNumber)
                .ToList();

            var cluster = new WorkflowCluster
            {
                Id = 2000 + candidates.Count,
                Name = category,
                Kind = "category",
                EvidencePhrase = evidence?.Text ?? category
            };
            cluster.Members.AddRange(memberIndices);
            cluster.Similarity = similarity;

            candidates.Add(new AutomationCandidate
            {
                Key = $"category-{2000 + candidates.Count}",
                Title = category,
                EvidencePhrase = cluster.EvidencePhrase,
                Cluster = cluster,
                Frequency = frequency,
                AutomationScore = score,
                BusinessImpact = impact,
                Confidence = confidence,
                Priority = score >= 85 ? "P1" : score >= 75 ? "P2" : "P3",
                EstimatedHoursSavedPerMonth = hoursPerMonth,
                AvgEffortHours = Math.Round(avgEffort, 2),
                ManualShare = Math.Round(manualShare, 2),
                CommonManualSteps = steps,
                SampleIncidents = samples
            });
        }

        candidates = candidates
            .OrderByDescending(c => c.EstimatedHoursSavedPerMonth)
            .ThenByDescending(c => c.AutomationScore)
            .ThenByDescending(c => c.Frequency)
            .ToList();

        return new AnalysisResult
        {
            Clusters = clusters,
            Candidates = candidates,
            Patterns = patterns,
            Mining = mining,
            ClassificationConfidence = Math.Round(confidences.Average(), 2),
            IncidentsWithWorkNotes = withWorkNotes,
            WorkNoteEntries = noteEntries,
            IncidentsWithClosureNotes = withClosure,
            WorkflowsCovered = covered,
            ResolutionCategories = incidents.Select(i => i.ResolutionCategory).Distinct().Count(),
            CauseThemes = incidents.Select(i => i.RcaPattern).Distinct().Count(),
            BoilerplateRemoved = mining.BoilerplateSentences,
            PatternsBeforeDedup = mining.RecurringPhraseCandidates
        };
    }

    public static InsightPipelineDto BuildPipeline(
        IReadOnlyList<Incident> incidents, AnalysisResult analysis, string source)
    {
        var months = MonthSpan(incidents);
        var mining = analysis.Mining;
        var workflowClusters = analysis.Clusters.Where(c => c.Kind == "workflow").ToList();
        var coverage = incidents.Count == 0 ? 0 : Math.Round(analysis.WorkflowsCovered * 100.0 / incidents.Count, 1);
        var avgCandidateScore = analysis.Candidates.Count == 0
            ? 0 : analysis.Candidates.Average(c => c.AutomationScore);
        var causeThemes = incidents
            .GroupBy(i => i.RcaPattern)
            .Where(g => g.Count() >= Math.Max(5, incidents.Count * 0.03))
            .Count();

        var stages = new List<PipelineStageDto>
        {
            new()
            {
                Key = "data",
                Title = "Historical Incident Data",
                Description = "Rows imported from the ServiceNow export are validated, de-duplicated and mapped onto the incident model.",
                Processed = incidents.Count,
                PatternsFound = incidents.Select(i => i.AssignmentGroup).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                Confidence = 100,
                Evidence = $"{source} · {months:0.#} months · {incidents.Min(i => i.OpenedDate):MMM yyyy} to {incidents.Max(i => i.OpenedDate):MMM yyyy}"
            },
            new()
            {
                Key = "pattern",
                Title = "Pattern Detection",
                Description = "Action-bearing phrases are mined from descriptions, work notes and closures, then collapsed into recurring operational patterns.",
                Processed = incidents.Count,
                PatternsFound = analysis.Patterns.Count,
                Confidence = Math.Round(Math.Clamp(analysis.ClassificationConfidence * 100, 40, 99), 0),
                Evidence = $"{analysis.PatternsBeforeDedup} recurring phrases found, {mining.BoilerplateSentences} boilerplate sentences removed, {mining.TokensAnalyzed:N0} tokens analysed"
            },
            new()
            {
                Key = "worknotes",
                Title = "Work Note Analysis",
                Description = "Every work-note entry is parsed for the manual steps engineers perform, which is where automation candidates come from.",
                Processed = analysis.IncidentsWithWorkNotes,
                PatternsFound = analysis.WorkNoteEntries,
                Confidence = incidents.Count == 0 ? 0 : Math.Round(analysis.IncidentsWithWorkNotes * 100.0 / incidents.Count, 0),
                Evidence = $"{analysis.WorkNoteEntries:N0} work-note entries across {analysis.IncidentsWithWorkNotes} incidents"
            },
            new()
            {
                Key = "resolution",
                Title = "Resolution Note Analysis",
                Description = "Closure and resolution notes are classified to learn how issues are actually fixed and what the root causes are.",
                Processed = analysis.IncidentsWithClosureNotes,
                PatternsFound = analysis.ResolutionCategories,
                Confidence = incidents.Count == 0 ? 0 : Math.Round(analysis.IncidentsWithClosureNotes * 100.0 / incidents.Count, 0),
                Evidence = $"{analysis.ResolutionCategories} resolution categories and {analysis.CauseThemes} root-cause themes detected"
            },
            new()
            {
                Key = "clustering",
                Title = "Issue Clustering",
                Description = "Incidents sharing the same recurring workflow are grouped into similarity clusters with a measured cohesion score.",
                Processed = incidents.Count,
                PatternsFound = workflowClusters.Count,
                Confidence = coverage,
                Evidence = $"{coverage:0.#}% of incidents belong to a detected recurring workflow across {workflowClusters.Count} clusters"
            },
            new()
            {
                Key = "automation",
                Title = "Automation Candidate Discovery",
                Description = "Each cluster is scored for repetitiveness, effort, manual handling and frequency to surface automation opportunities.",
                Processed = workflowClusters.Count,
                PatternsFound = analysis.Candidates.Count,
                Confidence = Math.Round(avgCandidateScore, 0),
                Evidence = analysis.Candidates.Count == 0
                    ? "No cluster met the automation threshold"
                    : $"Top candidate \"{analysis.Candidates[0].Title}\" scores {analysis.Candidates[0].AutomationScore:0}%"
            },
            new()
            {
                Key = "insights",
                Title = "Executive Insights",
                Description = "Volume, effort, risk and savings are rolled up into leadership-ready findings and a recommended automation roadmap.",
                Processed = incidents.Count,
                PatternsFound = causeThemes,
                Confidence = Math.Round(Math.Clamp(analysis.ClassificationConfidence * 100, 40, 99), 0),
                Evidence = $"{analysis.Candidates.Count} recommendations generated from {causeThemes} recurring root causes"
            }
        };

        return new InsightPipelineDto
        {
            Source = source,
            IncidentsProcessed = incidents.Count,
            MonthsCovered = Math.Round(months, 1),
            Stages = stages,
            PatternsIdentified = analysis.Patterns.Count,
            OverallConfidence = Math.Round(stages.Average(s => s.Confidence), 0),
            Explanation = "The system analyses historical incident work notes, resolution notes, and closure notes " +
                          "to identify recurring workflows and operational patterns. Every figure below is computed " +
                          "from the imported dataset - no sample values are used.",
            GeneratedAt = DateTime.UtcNow
        };
    }

    public static LeadershipSummaryDto BuildLeadershipSummary(
        IReadOnlyList<Incident> incidents, AnalysisResult analysis, AutomationPortfolioDto portfolio)
    {
        var months = MonthSpan(incidents);
        var topCategories = incidents
            .GroupBy(i => i.BusinessCategory)
            .OrderByDescending(g => g.Count())
            .Take(3)
            .ToList();
        var topShare = topCategories.Sum(g => g.Count()) * 100.0 / Math.Max(1, incidents.Count);
        var quarterlyHours = Math.Round(portfolio.TotalHoursSavedPerMonth * 3, 0);
        var topCandidates = analysis.Candidates.Take(3).ToList();
        var avgResolution = IncidentAnalytics.AvgResolutionHours(incidents);
        var reopenedRate = incidents.Count(i => i.IsReopened) * 100.0 / incidents.Count;

        var findings = topCategories
            .Select(g => $"{g.Key} - {g.Count()} incidents ({g.Count() * 100.0 / incidents.Count:0.#}% of demand)")
            .ToList();

        var benefits = new List<string>
        {
            $"Reduced manual effort across the {analysis.Candidates.Count} recurring workflows we detected",
            $"Faster resolution - average time to close today is {avgResolution:0.#} hours",
            "Improved operational visibility through repeatable, measurable patterns",
            "Greater automation coverage for the highest-volume support activities"
        };

        var recommendation = topCandidates.Count > 0
            ? $"Pilot automation for \"{topCandidates[0].Title}\" - {topCandidates[0].Frequency} incidents, " +
              $"{topCandidates[0].AutomationScore:0}% automation score, ~{topCandidates[0].EstimatedHoursSavedPerMonth:0} hours/month recoverable."
            : "Baseline the history for one more quarter before funding automation.";

        return new LeadershipSummaryDto
        {
            Title = "Operational Intelligence Summary",
            Intro = $"Review of {months:0.#} months of support history ({incidents.Count:N0} incidents) revealed " +
                    $"{analysis.Clusters.Count(c => c.Kind == "workflow")} recurring workflows covering the top service areas, " +
                    $"representing approximately {topShare:0.#}% of support demand.",
            KeyFindings = findings,
            PotentialBenefits = benefits,
            EstimatedQuarterlySavingsHours = quarterlyHours,
            EstimatedQuarterlySavingsCost = Math.Round(quarterlyHours * BlendedHourlyRate, 0),
            RecommendedNextStep = recommendation,
            ReopenRate = Math.Round(reopenedRate, 1),
            GeneratedAt = DateTime.UtcNow
        };
    }

    // ---------------------------------------------------------------------------

    private static double EstimateEffort(Incident incident)
    {
        var baseHours = 0.3
                        + incident.WorkNotes.Count * 0.18
                        + Math.Min(incident.ResolutionHours / 16.0, 2.5);

        var factor = IsEngineeringFix(incident) ? 0.55
            : incident.ResolutionCategory.Contains("Information", StringComparison.OrdinalIgnoreCase) ? 0.6
            : incident.ResolutionCategory.Contains("No Fault", StringComparison.OrdinalIgnoreCase) ? 0.4
            : 1.0;

        return Math.Round(Math.Clamp(baseHours * factor, 0.2, 8), 2);
    }

    private static bool IsEngineeringFix(Incident incident)
        => incident.ResolutionCategory.Contains("Code Fix", StringComparison.OrdinalIgnoreCase)
           || incident.ResolutionCategory.Contains("Release", StringComparison.OrdinalIgnoreCase);

    private static double ScoreIncident(Incident incident, WorkflowCluster cluster, double months)
    {
        var score = 35 + (cluster.Similarity * 0.4);

        if (cluster.Kind == "workflow")
        {
            var perMonth = cluster.Members.Count / Math.Max(months, 1);
            score += Math.Min(14, perMonth * 1.4);
            score += Math.Min(10, incident.EffortHours * 3);
            if (IsEngineeringFix(incident)) score -= 12;
        }
        else
        {
            score += Math.Min(6, incident.EffortHours * 1.5);
            score -= 10;
        }

        if (incident.IsCritical) score -= 4;

        return Math.Clamp(score, 35, 98);
    }

    private static Dictionary<string, double> BuildVector(string text)
    {
        var tokens = TextTools.Tokens(text);
        var vector = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var token in tokens)
            vector[token] = vector.GetValueOrDefault(token) + 1;

        var norm = Math.Sqrt(vector.Values.Sum(v => v * v));
        if (norm <= 0) return vector;
        foreach (var key in vector.Keys.ToList())
            vector[key] /= norm;
        return vector;
    }

    private static double Cohesion(IReadOnlyList<int> members, IReadOnlyList<Dictionary<string, double>> vectors)
    {
        if (members.Count <= 1) return 100;

        var sample = members.Count > 400
            ? members.Where((_, index) => index % (members.Count / 400 + 1) == 0).ToList()
            : members.ToList();

        var centroid = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var index in sample)
        {
            foreach (var (term, weight) in vectors[index])
                centroid[term] = centroid.GetValueOrDefault(term) + weight / sample.Count;
        }

        var norm = Math.Sqrt(centroid.Values.Sum(v => v * v));
        if (norm <= 0) return 0;
        foreach (var key in centroid.Keys.ToList())
            centroid[key] /= norm;

        var total = 0.0;
        foreach (var index in sample)
        {
            var vector = vectors[index];
            var dot = 0.0;
            foreach (var (term, weight) in vector)
            {
                if (centroid.TryGetValue(term, out var centre)) dot += weight * centre;
            }
            total += dot;
        }

        return Math.Clamp(total / sample.Count * 100, 5, 100);
    }

    private static double MonthSpan(IReadOnlyList<Incident> incidents)
    {
        if (incidents.Count == 0) return 1;
        var min = incidents.Min(i => i.OpenedDate);
        var max = incidents.Max(i => i.OpenedDate);
        var months = ((max.Year - min.Year) * 12) + max.Month - min.Month + 1;
        return Math.Max(months, 1);
    }
}
