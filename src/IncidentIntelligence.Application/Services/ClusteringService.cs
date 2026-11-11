using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Application.Models;
using IncidentIntelligence.Domain.Catalog;
using IncidentIntelligence.Domain.Entities;

namespace IncidentIntelligence.Application.Services;

public class ClusteringService : IClusteringService
{
    private static readonly string[] Palette =
    {
        "#2563EB", "#06B6D4", "#10B981", "#F59E0B", "#EF4444", "#8B5CF6"
    };

    private const int RepresentativesPerCluster = 6;

    private readonly IIncidentRepository _repository;

    public ClusteringService(IIncidentRepository repository) => _repository = repository;

    public async Task<ClusterGraphDto> GetClusterGraphAsync(CancellationToken cancellationToken = default)
    {
        var incidents = await _repository.GetAllAsync(cancellationToken);
        return Build(incidents);
    }

    internal static ClusterGraphDto Build(IReadOnlyList<Incident> incidents)
    {
        var clusters = new List<ClusterDto>();
        var nodes = new List<ClusterNode>();
        var links = new List<ClusterLink>();

        var grouped = incidents.GroupBy(i => i.ClusterId).OrderBy(g => g.Key).ToList();

        foreach (var group in grouped)
        {
            var list = group.ToList();
            var index = clusterIndex(group.Key);
            var color = Palette[index % Palette.Length];
            var name = list.FirstOrDefault(i => !string.IsNullOrWhiteSpace(i.SimilarityCluster))?.SimilarityCluster
                       ?? IncidentCatalog.Clusters.FirstOrDefault(c => c.Id == group.Key).Name
                       ?? $"Cluster {group.Key}";

            clusters.Add(new ClusterDto
            {
                Id = group.Key,
                Name = name,
                Size = list.Count,
                PrimaryCategory = Dominant(list.Select(i => i.BusinessCategory)),
                AverageAutomationScore = Math.Round(list.Average(i => i.AutomationScore), 1),
                AverageResolutionHours = Math.Round(list.Average(i => i.ResolutionHours), 1),
                CriticalCount = list.Count(i => i.IsCritical),
                ReopenedCount = list.Count(i => i.IsReopened),
                DominantRca = Dominant(list.Select(i => i.RcaPattern)),
                Color = color
            });

            var hubId = 10000 + group.Key;
            nodes.Add(new ClusterNode
            {
                Id = hubId,
                Label = name,
                Group = group.Key,
                Size = list.Count,
                Score = Math.Round(list.Average(i => i.AutomationScore), 1),
                Category = Dominant(list.Select(i => i.BusinessCategory)),
                Kind = "cluster",
                Color = color,
                IncidentNumber = string.Empty
            });

            var representatives = list
                .OrderByDescending(i => i.IsCritical)
                .ThenByDescending(i => i.AutomationScore)
                .ThenByDescending(i => i.OpenedDate)
                .Take(RepresentativesPerCluster)
                .ToList();

            foreach (var inc in representatives)
            {
                nodes.Add(new ClusterNode
                {
                    Id = inc.Id,
                    Label = inc.IncidentNumber,
                    Group = group.Key,
                    Size = 1,
                    Score = Math.Round(inc.AutomationScore, 1),
                    Category = inc.BusinessCategory,
                    Kind = "incident",
                    Color = color,
                    IncidentNumber = inc.IncidentNumber
                });

                links.Add(new ClusterLink
                {
                    Source = inc.Id,
                    Target = hubId,
                    Value = Math.Max(1, inc.AutomationScore / 20.0),
                    Kind = "member"
                });
            }
        }

        // Inter-cluster similarity links: clusters sharing dominant categories reinforce each other.
        for (var a = 0; a < clusters.Count; a++)
        {
            for (var b = a + 1; b < clusters.Count; b++)
            {
                if (clusters[a].PrimaryCategory == clusters[b].PrimaryCategory)
                {
                    links.Add(new ClusterLink
                    {
                        Source = 10000 + clusters[a].Id,
                        Target = 10000 + clusters[b].Id,
                        Value = 4,
                        Kind = "similarity"
                    });
                }
            }
        }

        return new ClusterGraphDto
        {
            Clusters = clusters,
            Nodes = nodes,
            Links = links
        };
    }

    private static int clusterIndex(int clusterId)
    {
        for (var i = 0; i < IncidentCatalog.Clusters.Length; i++)
            if (IncidentCatalog.Clusters[i].Id == clusterId) return i;
        return clusterId;
    }

    private static string Dominant(IEnumerable<string> values)
    {
        var top = values.Where(v => !string.IsNullOrWhiteSpace(v))
            .GroupBy(v => v)
            .OrderByDescending(g => g.Count())
            .FirstOrDefault();
        return top?.Key ?? "Unclassified";
    }
}
