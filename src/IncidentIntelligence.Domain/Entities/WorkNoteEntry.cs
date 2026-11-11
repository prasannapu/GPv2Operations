namespace IncidentIntelligence.Domain.Entities;

/// <summary>
/// A single entry on an incident's work-note timeline. Persisted as JSON.
/// </summary>
public class WorkNoteEntry
{
    public DateTime Timestamp { get; set; }
    public string Author { get; set; } = string.Empty;
    public string Entry { get; set; } = string.Empty;
    public string Kind { get; set; } = "Work";

    public WorkNoteEntry() { }

    public WorkNoteEntry(DateTime timestamp, string author, string entry, string kind = "Work")
    {
        Timestamp = timestamp;
        Author = author;
        Entry = entry;
        Kind = kind;
    }
}
