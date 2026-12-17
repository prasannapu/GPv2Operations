using System.Data.Common;
using IncidentIntelligence.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace IncidentIntelligence.Application.Services;

public sealed class InvestigationPlaybookSourceInitializer(
    PlaybookLibraryOptions options,
    IKnowledgeArticleRepository repository,
    IInvestigationPlaybookLibraryInitializer library,
    ILogger<InvestigationPlaybookSourceInitializer> logger) : IInvestigationPlaybookSourceInitializer
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (string.Equals(options.Source, "Json", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogInformation("Loading investigation playbooks from the JSON source.");
            var count = library.InitializeFromJson(options.FilePath);
            logger.LogInformation("Loaded {ArticleCount} investigation playbooks from JSON.", count);
            return;
        }

        if (!string.Equals(options.Source, "Postgres", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Unsupported Data:PlaybookSource value '{options.Source}'. Expected Json or Postgres.");
        }

        logger.LogInformation("Loading investigation playbooks from PostgreSQL.");
        try
        {
            var articles = await repository.GetAllAsync(cancellationToken);
            var count = library.InitializeFromPostgres(articles);
            logger.LogInformation(
                "Loaded {ArticleCount} investigation playbooks from PostgreSQL.",
                count);
        }
        catch (Exception exception) when (
            exception is DbException
                or InvalidDataException
                or InvalidOperationException
                or TimeoutException)
        {
            logger.LogWarning(
                "PostgreSQL playbook loading failed ({FailureType}); falling back to JSON.",
                exception.GetType().Name);
            var count = library.InitializeFromJson(options.FilePath);
            logger.LogInformation(
                "Loaded {ArticleCount} investigation playbooks from the JSON fallback.",
                count);
        }
    }
}
