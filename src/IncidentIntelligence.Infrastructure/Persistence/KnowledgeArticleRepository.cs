using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace IncidentIntelligence.Infrastructure.Persistence;

public sealed class KnowledgeArticleRepository(IncidentDbContext context) : IKnowledgeArticleRepository
{
    public async Task<IReadOnlyList<KnowledgeArticle>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await context.KnowledgeArticles
            .AsNoTracking()
            .OrderBy(article => article.SourceOrder)
            .ToListAsync(cancellationToken);
    }
}
