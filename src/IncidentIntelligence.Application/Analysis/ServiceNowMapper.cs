using System.Globalization;
using System.Text.RegularExpressions;
using IncidentIntelligence.Domain.Entities;
using IncidentIntelligence.Domain.Enums;

namespace IncidentIntelligence.Application.Analysis;

/// <summary>
/// Maps one row of a ServiceNow task export (CSV or Excel) onto the domain model.
/// Column names are matched case-insensitively and tolerantly so exports with slightly
/// different headers still import cleanly.
/// </summary>
public static partial class ServiceNowMapper
{
    private static readonly string[] DateFormats =
    {
        "dd/MMM/yyyy HH:mm:ss",
        "dd/MMM/yyyy HH:mm",
        "dd/MMM/yyyy",
        "yyyy-MM-dd HH:mm:ss",
        "yyyy-MM-dd'T'HH:mm:ss",
        "yyyy-MM-ddTHH:mm:ss.fffZ",
        "yyyy-MM-dd",
        "MM/dd/yyyy HH:mm:ss",
        "MM/dd/yyyy HH:mm"
    };

    [GeneratedRegex(@"(\d{1,2}/[A-Za-z]{3}/\d{4}\s+\d{1,2}:\d{2}(?::\d{2})?)\s+-\s+(.+?)\s+\(([^)]*)\)")]
    private static partial Regex NoteHeader();

    public static Incident Map(IReadOnlyDictionary<string, string?> row, int index)
    {
        var get = BuildGetter(row);

        var opened = ParseDate(get("opened_at"))
                     ?? DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);
        var closed = ParseDate(get("closed_at"));

        var workNotes = ParseNotes(get("work_notes"));
        var extra = ParseNotes(get("comments_and_work_notes"));
        if (extra.Count > 0)
        {
            var seen = workNotes.Select(n => n.Timestamp.Ticks ^ n.Entry.GetHashCode()).ToHashSet();
            foreach (var note in extra)
                if (seen.Add(note.Timestamp.Ticks ^ note.Entry.GetHashCode()))
                    workNotes.Add(note);
        }
        workNotes = workNotes.OrderBy(n => n.Timestamp).ToList();

        var closure = get("close_notes") ?? string.Empty;

        var number = get("number");
        if (string.IsNullOrWhiteSpace(number))
            number = $"IMP{index + 1:D6}";

        var incident = new Incident
        {
            IncidentNumber = number!.Trim(),
            ShortDescription = (get("short_description") ?? string.Empty).Trim(),
            AssignmentGroup = (get("assignment_group") ?? string.Empty).Trim(),
            OpenedBy = (get("opened_by") ?? string.Empty).Trim(),
            Priority = ParsePriority(get("priority")),
            Status = ParseStatus(get("state")),
            OpenedDate = opened,
            ClosedDate = closed,
            UpdatedDate = ParseDate(get("sys_updated_on")),
            ClosureNotes = closure.Trim(),
            ResolutionNotes = (get("resolution") ?? get("resolution_notes") ?? string.Empty).Trim(),
            WorkNotes = workNotes
        };

        if (incident.ClosedDate.HasValue)
            incident.ResolutionHours = Math.Round(Math.Max(0.1,
                (incident.ClosedDate.Value - incident.OpenedDate).TotalHours), 1);

        incident.IsCritical = incident.Priority == IncidentPriority.Critical;
        incident.IsReopened = DetectReopen(incident);

        return incident;
    }

    /// <summary>Splits a ServiceNow work-note blob into timestamped entries.</summary>
    public static List<WorkNoteEntry> ParseNotes(string? raw)
    {
        var entries = new List<WorkNoteEntry>();
        if (string.IsNullOrWhiteSpace(raw)) return entries;

        var text = raw.Replace("\r\n", "\n").Replace('\r', '\n');
        var matches = NoteHeader().Matches(text);
        if (matches.Count == 0)
        {
            var single = TextTools.Clean(text);
            if (single.Length > 0)
                entries.Add(new WorkNoteEntry(DateTime.MinValue, string.Empty, single, "Work"));
            return entries;
        }

        for (var i = 0; i < matches.Count; i++)
        {
            var match = matches[i];
            var start = match.Index + match.Length;
            var end = i + 1 < matches.Count ? matches[i + 1].Index : text.Length;
            var body = TextTools.Clean(text[start..end]);
            if (body.Length == 0) continue;

            var timestamp = ParseDate(match.Groups[1].Value) ?? DateTime.MinValue;
            var author = match.Groups[2].Value.Trim();
            var kind = match.Groups[3].Value.Contains("comment", StringComparison.OrdinalIgnoreCase)
                ? "Comment" : "Work";

            entries.Add(new WorkNoteEntry(timestamp, author, body, kind));
        }

        return entries;
    }

    private static bool DetectReopen(Incident incident)
    {
        if (incident.Status == IncidentStatus.Reopened) return true;
        if (incident.ClosedDate.HasValue || incident.ResolutionHours > 0)
            return false;

        // Conservative: only explicit reopen language, never the "please reopen the ticket" template.
        var text = string.Join(' ', incident.WorkNotes.Select(n => n.Entry)).ToLowerInvariant();
        return text.Contains("issue reappeared")
               || text.Contains("issue again")
               || text.Contains("happened again")
               || text.Contains("recurred")
               || text.Contains("reopened the ticket");
    }

    private static Func<string, string?> BuildGetter(IReadOnlyDictionary<string, string?> row)
    {
        var normalized = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var (key, value) in row)
        {
            if (key is null) continue;
            normalized[Normalize(key)] = value;
        }
        return name => normalized.GetValueOrDefault(Normalize(name));
    }

    private static string Normalize(string key)
        => key.Trim().ToLowerInvariant().Replace(" ", "_").Replace("-", "_");

    public static DateTime? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim() == "-") return null;
        var trimmed = value.Trim();
        if (DateTimeOffset.TryParseExact(trimmed, DateFormats, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var exact))
            return DateTime.SpecifyKind(exact.DateTime, DateTimeKind.Unspecified);
        if (DateTimeOffset.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            return DateTime.SpecifyKind(parsed.DateTime, DateTimeKind.Unspecified);
        return null;
    }

    private static IncidentPriority ParsePriority(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return IncidentPriority.Moderate;
        var v = value.Trim().ToLowerInvariant();

        if (v.Contains("p1") || v.StartsWith("1") || v.Contains("critical") || v.Contains("red"))
            return IncidentPriority.Critical;
        if (v.Contains("p2") || v.StartsWith("2") || v.Contains("high") || v.Contains("orange"))
            return IncidentPriority.High;
        if (v.Contains("p4") || v.Contains("p5") || v.StartsWith("4") || v.StartsWith("5") || v.Contains("low"))
            return IncidentPriority.Low;
        return IncidentPriority.Moderate;
    }

    private static IncidentStatus ParseStatus(string? value)
    {
        var v = (value ?? string.Empty).Trim().ToLowerInvariant();
        if (v.Contains("reopen")) return IncidentStatus.Reopened;
        if (v.Contains("resolved")) return IncidentStatus.Resolved;
        if (v.Contains("hold") || v.Contains("pending")) return IncidentStatus.OnHold;
        if (v.Contains("progress") || v.Contains("escalat") || v.Contains("active")) return IncidentStatus.InProgress;
        if (v.Contains("new")) return IncidentStatus.New;
        if (v.Contains("clos") || v.Contains("cancel") || v.Contains("complete")) return IncidentStatus.Closed;
        return IncidentStatus.Closed;
    }
}
