using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Application.Services;
using IncidentIntelligence.Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace IncidentIntelligence.Application.Tests;

public sealed class InvestigationPlaybookLibraryTests
{
    [Fact]
    public void InitializesTenPostgresRecordsAndPublishesOnlyApprovedPlaybooks()
    {
        var articles = Enumerable.Range(0, 10)
            .Select(index => CreateArticle(
                index,
                $"KB010{index:0000}",
                "1.0",
                index == 2 ? "Review" : "Published",
                index == 2 ? string.Empty : ActionableBody))
            .ToArray();
        var library = new InvestigationPlaybookLibrary();

        var initializedCount = library.InitializeFromPostgres(articles);

        Assert.Equal(10, initializedCount);
        Assert.Equal(9, library.All.Count);
        Assert.Null(library.FindGuidedPlaybook($"{articles[2].Number}-1.0"));
    }

    [Fact]
    public void RejectsAnEmptyPostgresSource()
    {
        var library = new InvestigationPlaybookLibrary();

        Assert.Throws<InvalidDataException>(() => library.InitializeFromPostgres([]));
    }

    [Fact]
    public void RejectsArticlesWithoutSanitizedDemoMarkers()
    {
        var unsanitizedArticle = CreateArticle(0, "KB0102013", "1.0", "Published", ActionableBody);
        unsanitizedArticle.ShortDescription = "Original article title";
        var library = new InvestigationPlaybookLibrary();

        Assert.Throws<InvalidDataException>(() => library.InitializeFromPostgres([unsanitizedArticle]));
    }

    [Fact]
    public void DoesNotOfferPublishedArticlesWithoutTwoMeaningfulSteps()
    {
        var article = CreateArticle(
            0,
            "KB0102013",
            "1.0",
            "Published",
            "This article provides general background but contains no procedural detail.");
        var library = new InvestigationPlaybookLibrary();
        library.InitializeFromPostgres([article]);

        Assert.Empty(library.All);
        Assert.Empty(library.Search("ticket visibility"));
        Assert.Null(library.FindGuidedPlaybook("KB0102013-1.0"));
    }

    [Fact]
    public async Task ResolvesOnlyTheRequestedArticleVersion()
    {
        var firstVersion = CreateArticle(0, "KB0102013", "1.0", "Published", ActionableBody);
        var secondVersion = CreateArticle(1, "KB0102013", "2.0", "Published", ActionableBody);
        var repository = new MemoryKnowledgeArticleRepository([firstVersion, secondVersion]);
        var library = new InvestigationPlaybookLibrary();
        library.InitializeFromPostgres([firstVersion, secondVersion]);
        var service = new KnowledgeArticleService(repository, library);

        var first = await service.GetByReferenceAsync("kb0102013", "1.0");
        var missing = await service.GetByReferenceAsync("KB0102013", "3.0");

        Assert.NotNull(first);
        Assert.Equal("1.0", first.Article.Version);
        Assert.Equal("KB0102013-1.0", first.PlaybookKey);
        Assert.Null(missing);
    }

    [Fact]
    public async Task MissingKbReturnsNoArticle()
    {
        var article = CreateArticle(0, "KB0102013", "1.0", "Published", ActionableBody);
        var repository = new MemoryKnowledgeArticleRepository([article]);
        var library = new InvestigationPlaybookLibrary();
        library.InitializeFromPostgres([article]);
        var service = new KnowledgeArticleService(repository, library);

        var missing = await service.GetByReferenceAsync("KB0102580", "1.0");

        Assert.Null(missing);
    }

    [Fact]
    public async Task PostgresInitializerDoesNotFallBackToJson()
    {
        var articles = Enumerable.Range(0, 10)
            .Select(index => CreateArticle(index, $"KB010{index:0000}", "1.0", "Published", ActionableBody))
            .ToArray();
        var repository = new MemoryKnowledgeArticleRepository(articles);
        var initializer = new RecordingLibraryInitializer();
        var sourceInitializer = new InvestigationPlaybookSourceInitializer(
            new PlaybookLibraryOptions { Source = "Postgres", FilePath = "must-not-be-read.json" },
            repository,
            initializer,
            NullLogger<InvestigationPlaybookSourceInitializer>.Instance);

        await sourceInitializer.InitializeAsync();

        Assert.Equal(10, initializer.PostgresCount);
        Assert.False(initializer.JsonWasCalled);
    }

    [Fact]
    public async Task ReviewArticleWithNoSourceBodyCannotStartGuidedInvestigation()
    {
        var article = CreateArticle(0, "KB0102514", "1.0", "Review", string.Empty);
        var repository = new MemoryKnowledgeArticleRepository([article]);
        var library = new InvestigationPlaybookLibrary();
        library.InitializeFromPostgres([article]);
        var service = new KnowledgeArticleService(repository, library);

        var result = await service.GetByReferenceAsync("KB0102514", "1.0");

        Assert.NotNull(result);
        Assert.False(result.Article.HasGuidedInvestigation);
        Assert.Null(result.PlaybookKey);
        Assert.Contains("not published", result.Article.GuidedInvestigationUnavailableReason);
        Assert.Empty(library.Search("service ticket in source but not portal"));
    }

    private const string ActionableBody = """
        Step 1: Confirm the source record
        Check whether the fictional ticket is present in the approved source view.
        Step 2: Compare ticket visibility
        Compare whether the same fictional ticket appears in the portal view.
        Expected outcome: The visibility result is recorded for the support owner.
        """;

    private static KnowledgeArticle CreateArticle(
        int sourceOrder,
        string number,
        string version,
        string workflow,
        string articleBody)
        => new()
        {
            SourceOrder = sourceOrder,
            Number = number,
            Version = version,
            ShortDescription = $"SANITIZED DEMO - Service ticket visibility {sourceOrder}",
            Author = "GPv2 Demo Content Team",
            Category = "Service Ticket Demo",
            Workflow = workflow,
            UpdatedRaw = "Sanitized demonstration material",
            ArticleBody = $"SANITIZED DEMONSTRATION MATERIAL. {articleBody}"
        };

    private sealed class MemoryKnowledgeArticleRepository(
        IReadOnlyList<KnowledgeArticle> articles) : IKnowledgeArticleRepository
    {
        public Task<IReadOnlyList<KnowledgeArticle>> GetAllAsync(
            CancellationToken cancellationToken = default)
            => Task.FromResult(articles);

        public Task<IReadOnlyList<KnowledgeArticle>> GetByNumberAsync(
            string number,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<KnowledgeArticle>>(
                articles.Where(article =>
                    string.Equals(article.Number, number, StringComparison.OrdinalIgnoreCase)).ToArray());
    }

    private sealed class RecordingLibraryInitializer : IInvestigationPlaybookLibraryInitializer
    {
        public int PostgresCount { get; private set; }
        public bool JsonWasCalled { get; private set; }

        public int InitializeFromJson(string? filePath)
        {
            JsonWasCalled = true;
            throw new InvalidOperationException("JSON fallback must not be used.");
        }

        public int InitializeFromPostgres(IReadOnlyList<KnowledgeArticle> articles)
        {
            PostgresCount = articles.Count;
            return articles.Count;
        }
    }
}
