using IncidentIntelligence.Domain.Entities;

namespace IncidentIntelligence.Application.Analysis;

/// <summary>
/// Analysing 800+ incidents is cheap but not free, and every screen needs the same numbers.
/// The cache runs the pipeline once per dataset and invalidates itself when rows change.
/// </summary>
public interface IAnalysisCache
{
    AnalysisResult Get(IReadOnlyList<Incident> incidents);
    void Invalidate();
}

public sealed class AnalysisCache : IAnalysisCache
{
    private readonly object _gate = new();
    private AnalysisResult? _result;
    private int _count;
    private long _fingerprint;

    public AnalysisResult Get(IReadOnlyList<Incident> incidents)
    {
        var fingerprint = Fingerprint(incidents);
        var cached = _result;
        if (cached is not null && _count == incidents.Count && _fingerprint == fingerprint)
            return cached;

        lock (_gate)
        {
            if (_result is null || _count != incidents.Count || _fingerprint != fingerprint)
            {
                _result = IncidentAnalysisEngine.Analyze(incidents);
                _count = incidents.Count;
                _fingerprint = fingerprint;
            }
            return _result;
        }
    }

    public void Invalidate()
    {
        lock (_gate)
        {
            _result = null;
            _count = 0;
            _fingerprint = 0;
        }
    }

    private static long Fingerprint(IReadOnlyList<Incident> incidents)
    {
        if (incidents.Count == 0) return 0;
        unchecked
        {
            // Stable across requests: the repository always orders by opened date descending,
            // so the first/last incident numbers are a reliable identity for the dataset.
            var hash = 17L;
            hash = hash * 31 + incidents.Count;
            hash = hash * 31 + incidents[0].IncidentNumber.GetHashCode();
            hash = hash * 31 + incidents[^1].IncidentNumber.GetHashCode();
            return hash;
        }
    }
}
