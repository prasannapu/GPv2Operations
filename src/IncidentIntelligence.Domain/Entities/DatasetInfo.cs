namespace IncidentIntelligence.Domain.Entities;

/// <summary>
/// Describes the dataset currently loaded into the platform (demo seed or imported Excel file).
/// A single row is kept so dashboards can show provenance and freshness.
/// </summary>
public class DatasetInfo
{
    public int Id { get; set; }

    public string Name { get; set; } = "GPv2 Demo Dataset";

    /// <summary>"Demo" for the built-in seed, "Excel" for an imported workbook.</summary>
    public string Source { get; set; } = "Demo";

    public string? FileName { get; set; }

    public DateTime ImportedAt { get; set; } = DateTime.UtcNow;

    public int IncidentCount { get; set; }
}
