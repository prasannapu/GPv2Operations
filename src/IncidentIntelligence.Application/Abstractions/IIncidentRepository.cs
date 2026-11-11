using IncidentIntelligence.Domain.Entities;

namespace IncidentIntelligence.Application.Abstractions;

/// <summary>
/// Persistence abstraction for incidents. Implemented by the Infrastructure layer.
/// </summary>
public interface IIncidentRepository
{
    Task<IReadOnlyList<Incident>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<Incident?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<Incident?> GetByNumberAsync(string incidentNumber, CancellationToken cancellationToken = default);

    Task<int> CountAsync(CancellationToken cancellationToken = default);

    /// <summary>Atomically replaces the whole incident set (used when a new export is imported).</summary>
    Task ReplaceAllAsync(IReadOnlyList<Incident> incidents, CancellationToken cancellationToken = default);

    /// <summary>Writes the AI-derived analytics fields (category, cluster, score, RCA...) back to the store.</summary>
    Task PersistEnrichmentAsync(IReadOnlyList<Incident> incidents, CancellationToken cancellationToken = default);

    /// <summary>Metadata describing the currently loaded dataset (provenance shown in the UI).</summary>
    Task<DatasetInfo?> GetDatasetInfoAsync(CancellationToken cancellationToken = default);

    Task SaveDatasetInfoAsync(DatasetInfo info, CancellationToken cancellationToken = default);
}

public interface ISupportKnowledgeRepository
{
    Task<IReadOnlyList<SupportModuleKnowledge>> GetAllAsync(CancellationToken cancellationToken = default);
}
