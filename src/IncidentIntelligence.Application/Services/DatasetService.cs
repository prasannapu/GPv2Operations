using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Application.Analysis;
using IncidentIntelligence.Application.Models;
using IncidentIntelligence.Domain.Entities;

namespace IncidentIntelligence.Application.Services;

/// <summary>
/// Loads the operational dataset and exposes its provenance. On startup it auto-loads the
/// bundled ServiceNow export so the CEO demo has real data without any manual step, and it
/// also accepts a freshly uploaded file which atomically replaces the current dataset.
/// </summary>
public class DatasetService : IDatasetService
{
    private readonly IIncidentRepository _repository;
    private readonly IIncidentFileReader _reader;
    private readonly IAnalysisCache _analysis;
    private readonly DatasetOptions _options;

    public DatasetService(
        IIncidentRepository repository,
        IIncidentFileReader reader,
        IAnalysisCache analysis,
        DatasetOptions options)
    {
        _repository = repository;
        _reader = reader;
        _analysis = analysis;
        _options = options;
    }

    public async Task<DatasetStatusDto> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        var info = await _repository.GetDatasetInfoAsync(cancellationToken);
        var incidents = await _repository.GetAllAsync(cancellationToken);
        var analysis = _analysis.Get(incidents);

        var months = incidents.Count == 0 ? 0 : IncidentAnalytics.MonthSpan(incidents);
        var period = incidents.Count == 0
            ? "-"
            : $"{incidents.Min(i => i.OpenedDate):dd MMM yyyy} - {incidents.Max(i => i.OpenedDate):dd MMM yyyy}";

        return new DatasetStatusDto
        {
            Name = info?.Name ?? "No dataset loaded",
            Source = info?.Source ?? "None",
            FileName = info?.FileName,
            Incidents = incidents.Count,
            Months = Math.Round(months, 1),
            Period = period,
            ImportedAt = info?.ImportedAt ?? DateTime.MinValue,
            AutomationOpportunities = analysis.Candidates.Count,
            Clusters = analysis.Clusters.Count(c => c.Kind == "workflow"),
            Patterns = analysis.Patterns.Count,
            WorkNoteEntries = analysis.WorkNoteEntries,
            ClassificationConfidence = analysis.ClassificationConfidence
        };
    }

    public async Task<DatasetStatusDto> EnsureLoadedAsync(CancellationToken cancellationToken = default)
    {
        if (await _repository.CountAsync(cancellationToken) == 0)
        {
            if (!_options.EnableCsvSeed)
                return await GetStatusAsync(cancellationToken);

            var path = _options.SeedFilePath;
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                await using var stream = File.OpenRead(path);
                return await ImportAsync(stream, Path.GetFileName(path), cancellationToken);
            }
            return await GetStatusAsync(cancellationToken);
        }

        // Existing data: make sure the AI analytics are persisted so every screen and
        // filter (category, cluster, RCA) sees the same enriched values, and warm the
        // cache so the first page load is instant.
        var incidents = await _repository.GetAllAsync(cancellationToken);
        _analysis.Get(incidents);
        if (incidents.Any(i => string.IsNullOrEmpty(i.BusinessCategory)))
            await _repository.PersistEnrichmentAsync(incidents, cancellationToken);

        return await GetStatusAsync(cancellationToken);
    }

    public async Task<DatasetStatusDto> ImportAsync(Stream stream, string fileName, CancellationToken cancellationToken = default)
    {
        if (!_reader.CanRead(fileName))
            throw new NotSupportedException($"Unsupported file type: {fileName}. Upload a CSV or XLSX export.");

        var incidents = await _reader.ReadAsync(stream, fileName, cancellationToken);
        await _repository.ReplaceAllAsync(incidents, cancellationToken);
        await _repository.SaveDatasetInfoAsync(new DatasetInfo
        {
            Name = Path.GetFileNameWithoutExtension(fileName),
            Source = "Imported",
            FileName = fileName,
            ImportedAt = DateTime.UtcNow,
            IncidentCount = incidents.Count
        }, cancellationToken);

        // Analyse once now (populates the cache and the derived fields) and persist the
        // enrichment so the explorer, clustering and drill-downs all agree.
        _analysis.Get(incidents);
        await _repository.PersistEnrichmentAsync(incidents, cancellationToken);

        return await GetStatusAsync(cancellationToken);
    }
}
