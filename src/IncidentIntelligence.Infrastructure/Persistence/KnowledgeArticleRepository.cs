using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace IncidentIntelligence.Infrastructure.Persistence;

public sealed class KnowledgeArticleRepository(
    IncidentDbContext context,
    PlaybookLibraryOptions playbookOptions,
    IInvestigationPlaybookLibrary playbooks) : IKnowledgeArticleRepository
{
    private const string DemoAuthor = "GPv2 Demo Content Team";
    private const string SanitizedTitlePrefix = "SANITIZED DEMO -";
    private const string SanitizedBodyPrefix = "SANITIZED DEMONSTRATION MATERIAL.";
    private const string SanitizedUpdatedMarker = "Sanitized demonstration material";

    public async Task<IReadOnlyList<KnowledgeArticle>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await GetSanitizedDemoArticles()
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

        return await GetSanitizedDemoArticles()
            .AsNoTracking()
            .Where(article => article.Number == number)
            .OrderBy(article => article.SourceOrder)
            .ToListAsync(cancellationToken);
    }

    private IQueryable<KnowledgeArticle> GetSanitizedDemoArticles()
        => context.KnowledgeArticles.Where(article =>
            article.Author == DemoAuthor
            && article.Category == "Service Ticket Demo"
            && article.ShortDescription.StartsWith(SanitizedTitlePrefix)
            && article.ArticleBody.StartsWith(SanitizedBodyPrefix)
            && article.UpdatedRaw.StartsWith(SanitizedUpdatedMarker));
}
