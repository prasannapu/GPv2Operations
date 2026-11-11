using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Domain.Entities;

namespace IncidentIntelligence.Infrastructure.Import;

/// <summary>
/// Reads a ServiceNow task export saved as XLSX (first sheet, first row = headers).
/// </summary>
public class XlsxIncidentFileReader : IIncidentFileReader
{
    public bool CanRead(string fileName)
    {
        var ext = Path.GetExtension(fileName);
        return ext.Equals(".xlsx", StringComparison.OrdinalIgnoreCase)
               || ext.Equals(".xlsm", StringComparison.OrdinalIgnoreCase);
    }

    public Task<IReadOnlyList<Incident>> ReadAsync(Stream stream, string fileName, CancellationToken cancellationToken = default)
    {
        var headers = new List<string>();
        var rows = new List<IReadOnlyList<string?>>();
        var headerSeen = false;

        foreach (var record in MiniExcelLibs.MiniExcel.Query(stream, useHeaderRow: true))
        {
            if (record is not IDictionary<string, object?> dict) continue;

            if (!headerSeen)
            {
                headers.AddRange(dict.Keys);
                headerSeen = true;
            }

            var row = headers.Select(h => dict.TryGetValue(h, out var v) ? ImportRows.ToText(v) : null).ToList();
            rows.Add(row);
        }

        if (!headerSeen)
            return Task.FromResult<IReadOnlyList<Incident>>(Array.Empty<Incident>());

        return Task.FromResult(ImportRows.Map(headers, rows));
    }
}
