using System.Globalization;
using IncidentIntelligence.Application.Analysis;
using IncidentIntelligence.Domain.Entities;

namespace IncidentIntelligence.Infrastructure.Import;

/// <summary>Shared row → incident mapping used by every file reader.</summary>
internal static class ImportRows
{
    public static IReadOnlyList<Incident> Map(IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyList<string?>> rows)
    {
        var incidents = new List<Incident>(rows.Count);
        for (var r = 0; r < rows.Count; r++)
        {
            var row = rows[r];
            if (row.All(string.IsNullOrWhiteSpace)) continue;

            var dict = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            for (var c = 0; c < headers.Count; c++)
                dict[headers[c]] = c < row.Count ? row[c] : null;

            var incident = ServiceNowMapper.Map(dict, incidents.Count);
            if (string.IsNullOrWhiteSpace(incident.ShortDescription) && incident.WorkNotes.Count == 0)
                continue;

            incidents.Add(incident);
        }
        return incidents;
    }

    public static string? ToText(object? value)
    {
        return value switch
        {
            null => null,
            string s => s,
            DateTime dt => dt.ToString("dd/MMM/yyyy HH:mm:ss", CultureInfo.InvariantCulture),
            bool b => b.ToString(),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture)
        };
    }
}
