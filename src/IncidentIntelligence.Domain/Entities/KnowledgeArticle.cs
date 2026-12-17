namespace IncidentIntelligence.Domain.Entities;

public sealed class KnowledgeArticle
{
    public long Id { get; set; }
    public int SourceOrder { get; set; }
    public string Number { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string ShortDescription { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Workflow { get; set; } = string.Empty;
    public string UpdatedRaw { get; set; } = string.Empty;
    public string ArticleBody { get; set; } = string.Empty;
}
