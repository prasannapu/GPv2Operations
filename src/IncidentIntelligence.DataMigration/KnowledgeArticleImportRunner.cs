using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using IncidentIntelligence.Domain.Entities;
using IncidentIntelligence.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

internal static class KnowledgeArticleImportRunner
{
    private const string PostgresConnectionEnvironmentVariable = "SUPABASE_POSTGRES_CONNECTION_STRING";
    private const string AddKnowledgeArticlesMigrationId = "20261216101158_AddKnowledgeArticles";
    private const int ExpectedArticleCount = 85;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static async Task<int> RunAsync(bool importRequested)
    {
        try
        {
            return await RunCoreAsync(importRequested);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(
                $"KB article {(importRequested ? "import" : "validation")} failed: " +
                $"{exception.GetType().Name}: {exception.Message}");
            return 1;
        }
    }

    public static async Task<int> CheckSourceAsync()
    {
        try
        {
            var articles = await ReadAndValidateSourceAsync();
            Console.WriteLine(
                $"KB source check passed: {articles.Count} records and " +
                $"{articles.Select(article => (article.Number, article.Version)).Distinct().Count()} unique " +
                "(number, version) pairs. No database connection was opened.");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(
                $"KB source validation failed: {exception.GetType().Name}: {exception.Message}");
            return 1;
        }
    }

    private static async Task<int> RunCoreAsync(bool importRequested)
    {
        var sourceArticles = await ReadAndValidateSourceAsync();
        var connectionString = Environment.GetEnvironmentVariable(PostgresConnectionEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Set {PostgresConnectionEnvironmentVariable} in the environment. " +
                "The connection string is never read from a source file or printed.");
        }

        var connectionStringBuilder = new NpgsqlConnectionStringBuilder(connectionString)
        {
            SearchPath = "public"
        };
        var options = new DbContextOptionsBuilder<IncidentDbContext>()
            .UseNpgsql(
                connectionStringBuilder.ConnectionString,
                npgsql => npgsql.MigrationsAssembly("IncidentIntelligence.PostgresMigrations"))
            .Options;

        await using var target = new IncidentDbContext(options);
        if (!importRequested)
        {
            await EnsureTargetReadyAsync(target);
            Console.WriteLine(
                $"KB validation passed: {sourceArticles.Count} source records, " +
                "AddKnowledgeArticles is applied, and public.KnowledgeArticles is empty. No records were inserted.");
            return 0;
        }

        await using var transaction =
            await target.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        await EnsureTargetReadyAsync(target);

        target.KnowledgeArticles.AddRange(sourceArticles);
        var savedCount = await target.SaveChangesAsync();
        if (savedCount != ExpectedArticleCount)
        {
            throw new InvalidOperationException(
                $"Expected to insert {ExpectedArticleCount} KB articles, but EF Core saved {savedCount} entries.");
        }

        await ValidateImportedArticlesAsync(target, sourceArticles);
        await transaction.CommitAsync();

        Console.WriteLine(
            $"KB article import completed and verified: {ExpectedArticleCount} records inserted in one transaction.");
        return 0;
    }

    private static async Task<List<KnowledgeArticle>> ReadAndValidateSourceAsync()
    {
        var sourcePath = FindSourceFile();
        var json = await File.ReadAllTextAsync(sourcePath);
        var sourceRecords = JsonSerializer.Deserialize<List<SourceKnowledgeArticle?>>(json, JsonOptions)
            ?? throw new InvalidOperationException("The KB source JSON must contain a top-level array.");

        if (sourceRecords.Count != ExpectedArticleCount)
        {
            throw new InvalidOperationException(
                $"Expected {ExpectedArticleCount} KB articles in the source JSON, but found {sourceRecords.Count}.");
        }

        var articles = new List<KnowledgeArticle>(sourceRecords.Count);
        var uniquePairs = new HashSet<(string Number, string Version)>();
        for (var index = 0; index < sourceRecords.Count; index++)
        {
            var source = sourceRecords[index]
                ?? throw new InvalidOperationException($"KB source record at array position {index} is null.");

            var article = new KnowledgeArticle
            {
                SourceOrder = index,
                Number = RequiredValue(source.Number, index, "number"),
                Version = RequiredValue(source.Version, index, "version"),
                ShortDescription = RequiredValue(source.ShortDescription, index, "shortDescription"),
                Author = RequiredValue(source.Author, index, "author"),
                Category = RequiredValue(source.Category, index, "category"),
                Workflow = RequiredValue(source.Workflow, index, "workflow"),
                UpdatedRaw = RequiredValue(source.Updated, index, "updated"),
                ArticleBody = RequiredValue(source.ArticleBody, index, "articleBody")
            };

            if (!uniquePairs.Add((article.Number, article.Version)))
            {
                throw new InvalidOperationException(
                    $"The KB source contains a duplicate (number, version) pair at array position {index}.");
            }

            articles.Add(article);
        }

        if (uniquePairs.Count != ExpectedArticleCount)
        {
            throw new InvalidOperationException(
                $"Expected {ExpectedArticleCount} unique (number, version) pairs, found {uniquePairs.Count}.");
        }

        return articles;
    }

    private static string FindSourceFile()
    {
        var startingPaths = new[] { Environment.CurrentDirectory, AppContext.BaseDirectory };
        foreach (var startingPath in startingPaths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            for (var directory = new DirectoryInfo(Path.GetFullPath(startingPath));
                 directory is not null;
                 directory = directory.Parent)
            {
                var candidate = Path.Combine(directory.FullName, "data", "knowledge", "kb_articles.json");
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        throw new FileNotFoundException(
            "Could not locate data/knowledge/kb_articles.json from the current or application directory.");
    }

    private static string RequiredValue(string? value, int sourceOrder, string fieldName)
        => value ?? throw new InvalidOperationException(
            $"KB source record at array position {sourceOrder} has a null or missing '{fieldName}' field.");

    private static async Task EnsureTargetReadyAsync(IncidentDbContext target)
    {
        var historyTableExists = await ReadBooleanAsync(
            target,
            """SELECT to_regclass('public."__EFMigrationsHistory"') IS NOT NULL;""");
        if (!historyTableExists)
        {
            throw new InvalidOperationException(
                "The public EF Core migrations history table does not exist.");
        }

        var migrationApplied = await ReadBooleanAsync(
            target,
            """
            SELECT EXISTS (
                SELECT 1
                FROM public."__EFMigrationsHistory"
                WHERE "MigrationId" = @migration_id
            );
            """,
            command =>
            {
                var parameter = command.CreateParameter();
                parameter.ParameterName = "migration_id";
                parameter.Value = AddKnowledgeArticlesMigrationId;
                command.Parameters.Add(parameter);
            });
        if (!migrationApplied)
        {
            throw new InvalidOperationException(
                $"PostgreSQL migration '{AddKnowledgeArticlesMigrationId}' is not recorded as applied.");
        }

        var tableExists = await ReadBooleanAsync(
            target,
            """SELECT to_regclass('public."KnowledgeArticles"') IS NOT NULL;""");
        if (!tableExists)
        {
            throw new InvalidOperationException(
                "The public.KnowledgeArticles table does not exist.");
        }

        var targetCount = await ReadCountAsync(
            target,
            """SELECT COUNT(*) FROM public."KnowledgeArticles";""");
        if (targetCount != 0)
        {
            throw new InvalidOperationException(
                $"public.KnowledgeArticles must be empty before import; found {targetCount} records.");
        }
    }

    private static async Task<bool> ReadBooleanAsync(
        IncidentDbContext context,
        string commandText,
        Action<DbCommand>? configure = null)
    {
        var result = await ExecuteScalarAsync(context, commandText, configure);
        return Convert.ToBoolean(result, CultureInfo.InvariantCulture);
    }

    private static async Task<long> ReadCountAsync(IncidentDbContext context, string commandText)
    {
        var result = await ExecuteScalarAsync(context, commandText);
        return Convert.ToInt64(result, CultureInfo.InvariantCulture);
    }

    private static async Task<object?> ExecuteScalarAsync(
        IncidentDbContext context,
        string commandText,
        Action<DbCommand>? configure = null)
    {
        var connection = context.Database.GetDbConnection();
        var closeConnectionAfterCommand = connection.State != ConnectionState.Open;
        if (closeConnectionAfterCommand)
        {
            await context.Database.OpenConnectionAsync();
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = commandText;
            if (context.Database.CurrentTransaction is { } transaction)
            {
                command.Transaction = transaction.GetDbTransaction();
            }

            configure?.Invoke(command);
            return await command.ExecuteScalarAsync();
        }
        finally
        {
            if (closeConnectionAfterCommand)
            {
                await context.Database.CloseConnectionAsync();
            }
        }
    }

    private static async Task ValidateImportedArticlesAsync(
        IncidentDbContext target,
        IReadOnlyList<KnowledgeArticle> expectedArticles)
    {
        var actualArticles = await target.KnowledgeArticles
            .AsNoTracking()
            .OrderBy(article => article.SourceOrder)
            .ToListAsync();
        if (actualArticles.Count != ExpectedArticleCount)
        {
            throw new InvalidOperationException(
                $"Post-import validation expected {ExpectedArticleCount} records, found {actualArticles.Count}.");
        }

        for (var index = 0; index < ExpectedArticleCount; index++)
        {
            var expected = expectedArticles[index];
            var actual = actualArticles[index];
            if (actual.SourceOrder != index || actual.SourceOrder != expected.SourceOrder)
            {
                throw new InvalidOperationException(
                    $"Post-import validation found an incorrect SourceOrder at source array position {index}.");
            }

            ValidateField(index, nameof(KnowledgeArticle.Number), expected.Number, actual.Number);
            ValidateField(index, nameof(KnowledgeArticle.Version), expected.Version, actual.Version);
            ValidateField(index, nameof(KnowledgeArticle.ShortDescription), expected.ShortDescription, actual.ShortDescription);
            ValidateField(index, nameof(KnowledgeArticle.Author), expected.Author, actual.Author);
            ValidateField(index, nameof(KnowledgeArticle.Category), expected.Category, actual.Category);
            ValidateField(index, nameof(KnowledgeArticle.Workflow), expected.Workflow, actual.Workflow);
            ValidateField(index, nameof(KnowledgeArticle.UpdatedRaw), expected.UpdatedRaw, actual.UpdatedRaw);
            ValidateField(index, nameof(KnowledgeArticle.ArticleBody), expected.ArticleBody, actual.ArticleBody);
        }
    }

    private static void ValidateField(int sourceOrder, string fieldName, string expected, string actual)
    {
        if (!string.Equals(expected, actual, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Post-import validation failed for field '{fieldName}' at source array position {sourceOrder}.");
        }
    }

    private sealed class SourceKnowledgeArticle
    {
        [JsonPropertyName("number")]
        public string? Number { get; init; }

        [JsonPropertyName("version")]
        public string? Version { get; init; }

        [JsonPropertyName("shortDescription")]
        public string? ShortDescription { get; init; }

        [JsonPropertyName("author")]
        public string? Author { get; init; }

        [JsonPropertyName("category")]
        public string? Category { get; init; }

        [JsonPropertyName("workflow")]
        public string? Workflow { get; init; }

        [JsonPropertyName("updated")]
        public string? Updated { get; init; }

        [JsonPropertyName("articleBody")]
        public string? ArticleBody { get; init; }
    }
}
