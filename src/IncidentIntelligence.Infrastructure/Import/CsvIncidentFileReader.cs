using System.Globalization;
using System.Text;
using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Application.Analysis;
using IncidentIntelligence.Domain.Entities;

namespace IncidentIntelligence.Infrastructure.Import;

/// <summary>
/// Reads a ServiceNow task export saved as CSV. Handles comma or tab delimited files,
/// quoted fields (RFC 4180) and Windows-1252 encoded text without external dependencies.
/// </summary>
public class CsvIncidentFileReader : IIncidentFileReader
{
    public bool CanRead(string fileName)
        => Path.GetExtension(fileName).Equals(".csv", StringComparison.OrdinalIgnoreCase)
           || Path.GetExtension(fileName).Equals(".txt", StringComparison.OrdinalIgnoreCase);

    public async Task<IReadOnlyList<Incident>> ReadAsync(Stream stream, string fileName, CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        var text = Decode(buffer.ToArray());

        var rows = Parse(text);
        if (rows.Count <= 1) return Array.Empty<Incident>();

        var headers = rows[0].Select(static h => (string?)h).ToList();
        var body = rows.Skip(1).Select(static r => (IReadOnlyList<string?>)r).ToList();
        return ImportRows.Map(headers, body);
    }

    private static string Decode(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);

        // No BOM: assume Windows-1252 (ServiceNow default), which is byte-identical to
        // Latin-1 above 0xA0 and only differs in the 0x80-0x9F range.
        var sb = new StringBuilder(bytes.Length);
        foreach (var b in bytes)
        {
            if (b < 0x80) sb.Append((char)b);
            else if (b < 0xA0) sb.Append(Cp1252[b - 0x80]);
            else sb.Append((char)b);
        }
        return sb.ToString();
    }

    private static readonly char[] Cp1252 =
    {
        '\u20AC','\u0081','\u201A','\u0192','\u201E','\u2026','\u2020','\u2021',
        '\u02C6','\u2030','\u0160','\u2039','\u0152','\u008D','\u017D','\u008F',
        '\u0090','\u2018','\u2019','\u201C','\u201D','\u2022','\u2013','\u2014',
        '\u02DC','\u2122','\u0161','\u203A','\u0153','\u009D','\u017E','\u0178'
    };

    internal static List<List<string>> Parse(string text)
    {
        var rows = new List<List<string>>();
        if (string.IsNullOrEmpty(text)) return rows;

        var delimiter = DetectDelimiter(text);
        var row = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                    else inQuotes = false;
                }
                else field.Append(c);
            }
            else if (c == '"') inQuotes = true;
            else if (c == delimiter)
            {
                row.Add(field.ToString());
                field.Clear();
            }
            else if (c == '\n')
            {
                row.Add(field.ToString());
                field.Clear();
                rows.Add(row);
                row = new List<string>();
            }
            else if (c == '\r') { /* handled by newline */ }
            else field.Append(c);
        }

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            rows.Add(row);
        }

        return rows;
    }

    private static char DetectDelimiter(string text)
    {
        var firstLine = text.AsSpan(0, Math.Min(text.Length, 4000)).ToString();
        var newline = firstLine.IndexOf('\n');
        var header = newline >= 0 ? firstLine[..newline] : firstLine;
        var commas = header.Count(c => c == ',');
        var tabs = header.Count(c => c == '\t');
        return tabs > commas ? '\t' : ',';
    }
}
