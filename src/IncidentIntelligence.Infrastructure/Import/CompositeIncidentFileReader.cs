using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Domain.Entities;

namespace IncidentIntelligence.Infrastructure.Import;

/// <summary>Dispatches to the first registered reader that supports the uploaded file type.</summary>
public class CompositeIncidentFileReader : IIncidentFileReader
{
    private readonly IReadOnlyList<IIncidentFileReader> _readers;

    public CompositeIncidentFileReader(IEnumerable<IIncidentFileReader> readers)
        => _readers = readers.ToList();

    public bool CanRead(string fileName) => _readers.Any(r => r.CanRead(fileName));

    public Task<IReadOnlyList<Incident>> ReadAsync(Stream stream, string fileName, CancellationToken cancellationToken = default)
    {
        var reader = _readers.FirstOrDefault(r => r.CanRead(fileName))
                     ?? throw new NotSupportedException($"Unsupported file type: {fileName}.");
        return reader.ReadAsync(stream, fileName, cancellationToken);
    }
}
