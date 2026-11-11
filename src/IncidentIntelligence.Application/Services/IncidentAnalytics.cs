using IncidentIntelligence.Application.Models;
using IncidentIntelligence.Domain.Entities;
using IncidentIntelligence.Domain.Enums;

namespace IncidentIntelligence.Application.Services;

/// <summary>
/// Pure, reusable analytical computations over a set of incidents.
/// Shared by the dashboard, insights and copilot modules so numbers always agree.
/// </summary>
internal static class IncidentAnalytics
{
    private static readonly string[] StopWords =
    {
        "the","a","an","and","or","to","of","for","in","on","at","is","was","were","be","been",
        "with","this","that","it","as","by","from","has","have","had","user","users","issue",
        "please","kindly","not","no","we","i","you","they","he","she","identified","found",
        "checked","verified","updated","note","notes","incident","ticket","gpv2","01","02"
    };

    public static double AvgResolutionHours(IEnumerable<Incident> incidents)
    {
        var resolved = incidents.Where(i => i.ResolutionHours > 0).Select(i => i.ResolutionHours).ToList();
        return resolved.Count == 0 ? 0 : Math.Round(resolved.Average(), 2);
    }

    public static int ReopenedCount(IEnumerable<Incident> incidents) => incidents.Count(i => i.IsReopened);

    public static int CriticalCount(IEnumerable<Incident> incidents) => incidents.Count(i => i.IsCritical);

    public static int HighPriorityCount(IEnumerable<Incident> incidents)
        => incidents.Count(i => i.Priority is IncidentPriority.Critical or IncidentPriority.High);

    /// <summary>Distinct people who raised at least one incident (<c>opened_by</c>).</summary>
    public static int ActiveUsers(IEnumerable<Incident> incidents)
        => incidents
            .Select(i => i.OpenedBy)
            .Where(o => !string.IsNullOrWhiteSpace(o))
            .Select(o => o.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();

    /// <summary>Share of incidents that match a detected recurring workflow (0–100).</summary>
    public static double KnowledgeCoverage(int workflowsCovered, int total)
        => total <= 0 ? 0 : Math.Round(workflowsCovered * 100.0 / total, 1);

    public static IReadOnlyList<MonthlyTrendPoint> MonthlyTrend(IReadOnlyList<Incident> incidents)
    {
        return incidents
            .GroupBy(i => new DateTime(i.OpenedDate.Year, i.OpenedDate.Month, 1))
            .OrderBy(g => g.Key)
            .Select(g => new MonthlyTrendPoint
            {
                Month = g.Key.ToString("MMM yyyy"),
                Total = g.Count(),
                Critical = g.Count(i => i.IsCritical),
                Reopened = g.Count(i => i.IsReopened),
                Resolved = g.Count(i => i.ClosedDate.HasValue)
            })
            .ToList();
    }

    public static IReadOnlyList<CategoryDistributionPoint> CategoryDistribution(IReadOnlyList<Incident> incidents)
    {
        var total = Math.Max(incidents.Count, 1);
        return incidents
            .GroupBy(i => i.BusinessCategory)
            .Select(g => new CategoryDistributionPoint
            {
                Category = g.Key,
                Count = g.Count(),
                Percentage = Math.Round(g.Count() * 100.0 / total, 1)
            })
            .OrderByDescending(p => p.Count)
            .ToList();
    }

    public static IReadOnlyList<ResolutionBreakdownPoint> ResolutionBreakdown(IReadOnlyList<Incident> incidents)
    {
        return incidents
            .GroupBy(i => i.ResolutionCategory)
            .Select(g => new ResolutionBreakdownPoint { Resolution = g.Key, Count = g.Count() })
            .OrderByDescending(p => p.Count)
            .ToList();
    }

    public static IReadOnlyList<HeatmapPoint> Heatmap(IReadOnlyList<Incident> incidents)
    {
        return incidents
            .GroupBy(i => new { Day = i.OpenedDate.DayOfWeek, Hour = i.OpenedDate.Hour })
            .Select(g => new HeatmapPoint
            {
                Day = g.Key.Day.ToString()[..3],
                Hour = g.Key.Hour,
                Count = g.Count()
            })
            .ToList();
    }

    public static IReadOnlyList<RcaPatternPoint> RcaPatterns(IReadOnlyList<Incident> incidents)
    {
        var total = Math.Max(incidents.Count, 1);
        return incidents
            .Where(i => !string.IsNullOrWhiteSpace(i.RcaPattern))
            .GroupBy(i => i.RcaPattern)
            .Select(g => new RcaPatternPoint
            {
                Pattern = g.Key,
                Count = g.Count(),
                Percentage = Math.Round(g.Count() * 100.0 / total, 1)
            })
            .OrderByDescending(p => p.Count)
            .ToList();
    }

    public static (Incident? top, string name, double share) TopCategory(IReadOnlyList<Incident> incidents)
    {
        var g = incidents.GroupBy(i => i.BusinessCategory).OrderByDescending(x => x.Count()).FirstOrDefault();
        if (g is null) return (null, "N/A", 0);
        return (g.First(), g.Key, Math.Round(g.Count() * 100.0 / Math.Max(incidents.Count, 1), 1));
    }

    public static string[] Keywords(string? text, int max = 8)
    {
        if (string.IsNullOrWhiteSpace(text)) return Array.Empty<string>();
        return text.ToLowerInvariant()
            .Split(new[] { ' ', '\n', '\r', '\t', '.', ',', ';', ':', '(', ')', '/', '-', '_', '"', '\'' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.Trim())
            .Where(t => t.Length > 3 && !StopWords.Contains(t) && !t.All(char.IsDigit))
            .GroupBy(t => t)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key)
            .Take(max)
            .Select(g => g.Key)
            .ToArray();
    }

    /// <summary>
    /// Months of active history. Uses the 5th-95th percentile window so a handful of old
    /// imported rows cannot distort per-month rates (savings, frequency, volume).
    /// </summary>
    public static double MonthSpan(IReadOnlyList<Incident> incidents)
    {
        if (incidents.Count == 0) return 1;
        var ordered = incidents.Select(i => i.OpenedDate.Ticks).OrderBy(t => t).ToList();
        var low = ordered[(int)((ordered.Count - 1) * 0.05)];
        var high = ordered[(int)((ordered.Count - 1) * 0.95)];
        var lowDate = new DateTime(low);
        var highDate = new DateTime(high);
        var months = ((highDate.Year - lowDate.Year) * 12) + highDate.Month - lowDate.Month + 1;
        return Math.Max(months, 1);
    }

    /// <summary>Full observed range, used for provenance display only.</summary>
    public static double TotalSpan(IReadOnlyList<Incident> incidents)
    {
        if (incidents.Count == 0) return 0;
        var min = incidents.Min(i => i.OpenedDate);
        var max = incidents.Max(i => i.OpenedDate);
        return ((max.Year - min.Year) * 12) + max.Month - min.Month + 1;
    }

    public static string ConfidenceFor(double score) => score switch
    {
        >= 90 => "Very High",
        >= 80 => "High",
        >= 70 => "Medium",
        _ => "Low"
    };

    public static AutomationConfidence ConfidenceEnumFor(double score) => score switch
    {
        >= 90 => AutomationConfidence.VeryHigh,
        >= 80 => AutomationConfidence.High,
        >= 70 => AutomationConfidence.Medium,
        _ => AutomationConfidence.Low
    };
}
