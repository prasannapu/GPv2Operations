using System.Text;
using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Application.Common;
using IncidentIntelligence.Application.Models;
using IncidentIntelligence.Domain.Entities;

namespace IncidentIntelligence.Application.Services;

public class IncidentQueryService : IIncidentQueryService
{
    private readonly IIncidentRepository _repository;

    public IncidentQueryService(IIncidentRepository repository) => _repository = repository;

    public async Task<PagedResult<IncidentListItemDto>> SearchAsync(IncidentQuery query, CancellationToken cancellationToken = default)
    {
        var all = await _repository.GetAllAsync(cancellationToken);
        IEnumerable<Incident> filtered = all;

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            filtered = filtered.Where(i =>
                i.IncidentNumber.ToLowerInvariant().Contains(term) ||
                i.ShortDescription.ToLowerInvariant().Contains(term) ||
                i.BusinessCategory.ToLowerInvariant().Contains(term) ||
                i.ResolutionNotes.ToLowerInvariant().Contains(term) ||
                i.SimilarityCluster.ToLowerInvariant().Contains(term));
        }

        if (query.From.HasValue) filtered = filtered.Where(i => i.OpenedDate >= query.From.Value.Date);
        if (query.To.HasValue) filtered = filtered.Where(i => i.OpenedDate <= query.To.Value.Date.AddDays(1).AddTicks(-1));
        if (!string.IsNullOrWhiteSpace(query.Category)) filtered = filtered.Where(i => i.BusinessCategory == query.Category);
        if (!string.IsNullOrWhiteSpace(query.Group)) filtered = filtered.Where(i => i.AssignmentGroup == query.Group);
        if (!string.IsNullOrWhiteSpace(query.ResolutionType)) filtered = filtered.Where(i => i.ResolutionCategory == query.ResolutionType);
        if (!string.IsNullOrWhiteSpace(query.Cluster)) filtered = filtered.Where(i => i.SimilarityCluster == query.Cluster);

        if (!string.IsNullOrWhiteSpace(query.Priority) && Enum.TryParse<Domain.Enums.IncidentPriority>(query.Priority, true, out var pr))
            filtered = filtered.Where(i => i.Priority == pr);

        if (!string.IsNullOrWhiteSpace(query.Status) && Enum.TryParse<Domain.Enums.IncidentStatus>(query.Status, true, out var st))
            filtered = filtered.Where(i => i.Status == st);

        filtered = ApplySort(filtered, query.SortBy, query.SortDir);

        var total = filtered.Count();
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 200);

        var items = filtered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(Map)
            .ToList();

        return new PagedResult<IncidentListItemDto>
        {
            Items = items,
            Total = total,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<IncidentDetailDto?> GetDetailAsync(int id, CancellationToken cancellationToken = default)
    {
        var incident = await _repository.GetByIdAsync(id, cancellationToken);
        return incident is null ? null : MapDetail(incident);
    }

    public async Task<IncidentFilterOptionsDto> GetFilterOptionsAsync(CancellationToken cancellationToken = default)
    {
        var all = await _repository.GetAllAsync(cancellationToken);
        return new IncidentFilterOptionsDto
        {
            Categories = all.Select(i => i.BusinessCategory).Distinct().OrderBy(x => x).ToList(),
            Groups = all.Select(i => i.AssignmentGroup).Distinct().OrderBy(x => x).ToList(),
            Priorities = all.Select(i => i.Priority.ToString()).Distinct().OrderBy(x => x).ToList(),
            Resolutions = all.Select(i => i.ResolutionCategory).Distinct().OrderBy(x => x).ToList(),
            Statuses = all.Select(i => i.Status.ToString()).Distinct().OrderBy(x => x).ToList(),
            Clusters = all.Select(i => i.SimilarityCluster).Where(x => x.Length > 0).Distinct().OrderBy(x => x).ToList()
        };
    }

    private static IEnumerable<Incident> ApplySort(IEnumerable<Incident> source, string? sortBy, string? sortDir)
    {
        var desc = string.Equals(sortDir, "desc", StringComparison.OrdinalIgnoreCase);
        Func<Incident, object> key = (sortBy?.ToLowerInvariant()) switch
        {
            "automationscore" => i => i.AutomationScore,
            "priority" => i => i.Priority,
            "resolution" => i => i.ResolutionHours,
            "number" => i => i.IncidentNumber,
            _ => i => i.OpenedDate
        };
        return desc ? source.OrderByDescending(key) : source.OrderBy(key);
    }

    internal static IncidentListItemDto Map(Incident i) => new()
    {
        Id = i.Id,
        IncidentNumber = i.IncidentNumber,
        ShortDescription = i.ShortDescription,
        BusinessCategory = i.BusinessCategory,
        ResolutionCategory = i.ResolutionCategory,
        AssignmentGroup = i.AssignmentGroup,
        Priority = i.Priority.ToString(),
        Status = i.Status.ToString(),
        AutomationScore = Math.Round(i.AutomationScore, 1),
        SimilarityCluster = i.SimilarityCluster,
        ClusterId = i.ClusterId,
        RcaPattern = i.RcaPattern,
        OpenedDate = i.OpenedDate,
        ClosedDate = i.ClosedDate,
        ResolutionHours = Math.Round(i.ResolutionHours, 1),
        IsCritical = i.IsCritical,
        IsReopened = i.IsReopened
    };

    internal static IncidentDetailDto MapDetail(Incident i) => new()
    {
        Id = i.Id,
        IncidentNumber = i.IncidentNumber,
        ShortDescription = i.ShortDescription,
        BusinessCategory = i.BusinessCategory,
        ResolutionCategory = i.ResolutionCategory,
        AssignmentGroup = i.AssignmentGroup,
        Priority = i.Priority.ToString(),
        Status = i.Status.ToString(),
        AutomationScore = Math.Round(i.AutomationScore, 1),
        SimilarityCluster = i.SimilarityCluster,
        ClusterId = i.ClusterId,
        RcaPattern = i.RcaPattern,
        OpenedDate = i.OpenedDate,
        ClosedDate = i.ClosedDate,
        ResolutionHours = Math.Round(i.ResolutionHours, 1),
        IsCritical = i.IsCritical,
        IsReopened = i.IsReopened,
        ResolutionNotes = i.ResolutionNotes,
        ClosureNotes = i.ClosureNotes,
        EffortHours = i.EffortHours,
        WorkNotes = i.WorkNotes
            .OrderBy(w => w.Timestamp)
            .Select(w => new WorkNoteDto
            {
                Timestamp = w.Timestamp,
                Author = w.Author,
                Entry = w.Entry,
                Kind = w.Kind
            })
            .ToList(),
        AiSummary = BuildAiSummary(i),
        SuggestedRca = BuildSuggestedRca(i)
    };

    private static string BuildAiSummary(Incident i)
    {
        var sb = new StringBuilder();
        sb.Append($"{i.IncidentNumber} is a {i.Priority} priority {i.BusinessCategory} incident assigned to {i.AssignmentGroup}. ");
        sb.Append($"It was resolved via \"{i.ResolutionCategory}\" in {i.ResolutionHours:0.#} hours");
        sb.Append(i.ClosedDate.HasValue ? $" and closed on {i.ClosedDate:dd MMM yyyy}. " : ". ");
        sb.Append($"The incident clusters under \"{i.SimilarityCluster}\" and matches the recurring pattern \"{i.RcaPattern}\". ");
        sb.Append($"Automation suitability is {i.AutomationScore:0}%");
        sb.Append(i.IsReopened ? ", and it was reopened at least once, indicating the initial fix did not fully hold." : ".");
        return sb.ToString();
    }

    private static string BuildSuggestedRca(Incident i)
    {
        var sb = new StringBuilder();
        sb.Append($"Primary driver: {i.RcaPattern}. ");
        sb.Append($"Likely contributing factors were examined across {i.WorkNotes.Count} work-note updates during triage. ");
        sb.Append(i.AutomationScore >= 70
            ? "Given the high repetition and deterministic steps, this class of incident is a strong candidate for automated self-healing."
            : "This incident required investigative effort and is best addressed through monitoring and knowledge-base guidance rather than full automation.");
        return sb.ToString();
    }
}
