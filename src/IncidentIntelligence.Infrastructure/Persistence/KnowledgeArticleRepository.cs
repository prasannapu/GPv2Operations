using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace IncidentIntelligence.Infrastructure.Persistence;

public sealed class KnowledgeArticleRepository(
    IncidentDbContext context,
    PlaybookLibraryOptions playbookOptions,
    IInvestigationPlaybookLibrary playbooks) : IKnowledgeArticleRepository
{
    public async Task<IReadOnlyList<KnowledgeArticle>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await context.KnowledgeArticles
            .AsNoTracking()
            .OrderBy(article => article.SourceOrder)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<KnowledgeArticle>> GetByNumberAsync(
        string number,
        CancellationToken cancellationToken = default)
    {
        if (string.Equals(playbookOptions.Source, "Json", StringComparison.OrdinalIgnoreCase))
            return playbooks.GetArticlesByNumber(number);

        if (!string.Equals(playbookOptions.Source, "Postgres", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"Unsupported Data:PlaybookSource value '{playbookOptions.Source}'. Expected Json or Postgres.");

        if (context.Database.ProviderName != "Npgsql.EntityFrameworkCore.PostgreSQL")
            throw new InvalidOperationException(
                "Data:PlaybookSource is Postgres, but the configured database provider is not PostgreSQL.");

        return await context.KnowledgeArticles
            .AsNoTracking()
            .Where(article => article.Number == number)
            .OrderBy(article => article.SourceOrder)
            .ToListAsync(cancellationToken);
    }
}
