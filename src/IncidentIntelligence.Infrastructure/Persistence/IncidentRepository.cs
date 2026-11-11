using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace IncidentIntelligence.Infrastructure.Persistence;

public class IncidentRepository : IIncidentRepository
{
    private readonly IncidentDbContext _context;

    public IncidentRepository(IncidentDbContext context) => _context = context;

    public async Task<IReadOnlyList<Incident>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Incidents
            .AsNoTracking()
            .OrderByDescending(i => i.OpenedDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<Incident?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _context.Incidents
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
    }

    public async Task<Incident?> GetByNumberAsync(string incidentNumber, CancellationToken cancellationToken = default)
    {
        return await _context.Incidents
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.IncidentNumber == incidentNumber, cancellationToken);
    }

    public Task<int> CountAsync(CancellationToken cancellationToken = default)
        => _context.Incidents.CountAsync(cancellationToken);

    public async Task ReplaceAllAsync(IReadOnlyList<Incident> incidents, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        _context.Incidents.RemoveRange(_context.Incidents);
        await _context.SaveChangesAsync(cancellationToken);

        // Clear tracked entities so imported rows get fresh identities.
        _context.ChangeTracker.Clear();

        await _context.Incidents.AddRangeAsync(incidents, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task PersistEnrichmentAsync(IReadOnlyList<Incident> incidents, CancellationToken cancellationToken = default)
    {
        _context.ChangeTracker.Clear();
        foreach (var incident in incidents)
        {
            var entry = _context.Attach(incident);
            entry.Property(i => i.BusinessCategory).IsModified = true;
            entry.Property(i => i.ResolutionCategory).IsModified = true;
            entry.Property(i => i.AutomationScore).IsModified = true;
            entry.Property(i => i.ClusterId).IsModified = true;
            entry.Property(i => i.SimilarityCluster).IsModified = true;
            entry.Property(i => i.RcaPattern).IsModified = true;
            entry.Property(i => i.EffortHours).IsModified = true;
            entry.Property(i => i.ResolutionHours).IsModified = true;
            entry.Property(i => i.IsCritical).IsModified = true;
            entry.Property(i => i.IsReopened).IsModified = true;
        }
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<DatasetInfo?> GetDatasetInfoAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Datasets
            .AsNoTracking()
            .OrderByDescending(d => d.ImportedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task SaveDatasetInfoAsync(DatasetInfo info, CancellationToken cancellationToken = default)
    {
        var existing = await _context.Datasets.ToListAsync(cancellationToken);
        _context.Datasets.RemoveRange(existing);
        await _context.Datasets.AddAsync(info, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
