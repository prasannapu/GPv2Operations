namespace IncidentIntelligence.Domain.Entities;

public sealed class SupportModuleKnowledge
{
    public int Id { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Purpose { get; set; } = string.Empty;
    public string ArchitectureSummary { get; set; } = string.Empty;
    public string ExecutiveSummary { get; set; } = string.Empty;
    public List<SupportKnowledgeSection> Sections { get; set; } = new();
}

public sealed class SupportKnowledgeSection
{
    public int Id { get; set; }
    public int ModuleId { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Status { get; set; } = "Not documented";
    public int DisplayOrder { get; set; }
    public SupportModuleKnowledge Module { get; set; } = null!;
    public List<SupportKnowledgeItem> Items { get; set; } = new();
}

public sealed class SupportKnowledgeItem
{
    public int Id { get; set; }
    public int SectionId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string BusinessValue { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
    public SupportKnowledgeSection Section { get; set; } = null!;
}