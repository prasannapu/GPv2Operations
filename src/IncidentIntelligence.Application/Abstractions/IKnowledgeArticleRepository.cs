using IncidentIntelligence.Domain.Entities;

namespace IncidentIntelligence.Application.Abstractions;

public interface IKnowledgeArticleRepository
{
    Task<IReadOnlyList<KnowledgeArticle>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<KnowledgeArticle>> GetByNumberAsync(
        string number,
        CancellationToken cancellationToken = default);
}
