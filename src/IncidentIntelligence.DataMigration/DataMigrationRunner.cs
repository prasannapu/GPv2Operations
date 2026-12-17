using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using IncidentIntelligence.Domain.Entities;
using IncidentIntelligence.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

internal static class DataMigrationRunner
{
    private const string SqlitePathEnvironmentVariable = "SQLITE_SOURCE_PATH";
    private const string PostgresConnectionEnvironmentVariable = "SUPABASE_POSTGRES_CONNECTION_STRING";
    private const string InitialMigrationId = "20261216071838_InitialPostgres";
    private const string PostgresMigrationsAssembly = "IncidentIntelligence.PostgresMigrations";
    private const int ExpectedIncidentCount = 861;
    private const int ExpectedDatasetCount = 1;
    private const int ExpectedModuleCount = 7;
    private const int ExpectedSectionCount = 145;
    private const int ExpectedKnowledgeItemCount = 207;
    private const int ExpectedWorkNoteCount = 15535;

    private static readonly (string Name, long ExpectedCount)[] ExpectedCounts =
    [
        ("Incidents", ExpectedIncidentCount),
        ("Datasets", ExpectedDatasetCount),
        ("SupportModules", ExpectedModuleCount),
        ("SupportKnowledgeSections", ExpectedSectionCount),
        ("SupportKnowledgeItems", ExpectedKnowledgeItemCount)
    ];

    private static readonly string[] IdentityTables =
    [
        "Incidents",
        "Datasets",
        "SupportModules",
        "SupportKnowledgeSections",
        "SupportKnowledgeItems"
    ];

    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Length == 1 && args[0] == "--check-model")
        {
            return CheckProviderModels();
        }

        if (args.Length == 1 && args[0] == "--validate-kbs")
        {
            return await KnowledgeArticleImportRunner.RunAsync(importRequested: false);
        }

        if (args.Length == 1 && args[0] == "--check-kbs-source")
        {
            return await KnowledgeArticleImportRunner.CheckSourceAsync();
        }

        if (args.Length == 1 && args[0] == "--import-kbs")
        {
            return await KnowledgeArticleImportRunner.RunAsync(importRequested: true);
        }

        var transferRequested = args.Length == 1 && args[0] == "--transfer";
        if (args.Length > 1
            || (args.Length == 1 && args[0] is not "--transfer" and not "--validate"))
        {
            Console.Error.WriteLine(
                "Usage: IncidentIntelligence.DataMigration " +
                "[--validate|--transfer|--check-model|--check-kbs-source|--validate-kbs|--import-kbs]");
            return 2;
        }

        try
        {
            return await RunCoreAsync(transferRequested);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(
                $"Data migration {(transferRequested ? "failed" : "validation failed")}: " +
                $"{exception.GetType().Name}: {exception.Message}");
            return 1;
        }
    }

    private static int CheckProviderModels()
    {
        var sqliteOptions = new DbContextOptionsBuilder<IncidentDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;
        var postgresOptions = new DbContextOptionsBuilder<IncidentDbContext>()
            .UseNpgsql(
                "Host=localhost;Database=incident_intelligence_model_check",
                options => options.MigrationsAssembly(PostgresMigrationsAssembly))
            .Options;

        using var sqlite = new IncidentDbContext(sqliteOptions);
        using var postgres = new IncidentDbContext(postgresOptions);

        var sqliteModel = sqlite.Model;
        ValidatePostgresDateTimeMappings(postgres);
        ValidateKnowledgeArticleModel(sqlite, postgres);
        var postgresIncident = postgres.Model.FindEntityType(typeof(Incident))
            ?? throw new InvalidOperationException("Incident is missing from the PostgreSQL EF model.");
        var workNotes = postgresIncident.FindNavigation(nameof(Incident.WorkNotes))
            ?? throw new InvalidOperationException("WorkNotes is missing from the PostgreSQL EF model.");
        var postgresWorkNoteTimestamp = workNotes.TargetEntityType.FindProperty(nameof(WorkNoteEntry.Timestamp))
            ?? throw new InvalidOperationException("WorkNoteEntry.Timestamp is missing from the PostgreSQL EF model.");
        var sqliteIncidentType = sqliteModel.FindEntityType(typeof(Incident))
            ?? throw new InvalidOperationException("Incident is missing from the SQLite EF model.");
        var sqliteWorkNotes = sqliteIncidentType.FindNavigation(nameof(Incident.WorkNotes))
            ?? throw new InvalidOperationException("WorkNotes is missing from the SQLite EF model.");
        var sqliteWorkNoteTimestamp = sqliteWorkNotes.TargetEntityType
            .FindProperty(nameof(WorkNoteEntry.Timestamp))
            ?? throw new InvalidOperationException("WorkNoteEntry.Timestamp is missing from the SQLite EF model.");
        var workNoteTimestampType = postgresWorkNoteTimestamp.GetRelationalTypeMapping().StoreType;
        var sqliteWorkNoteTimestampType = sqliteWorkNoteTimestamp.GetRelationalTypeMapping().StoreType;

        var sqliteOpenedDateType = sqliteIncidentType
            .FindProperty(nameof(Incident.OpenedDate))!
            .GetRelationalTypeMapping()
            .StoreType;
        if (string.Equals(sqliteOpenedDateType, "timestamp without time zone", StringComparison.OrdinalIgnoreCase)
            || string.Equals(sqliteOpenedDateType, "timestamp with time zone", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "The SQLite Incident model unexpectedly uses a PostgreSQL timestamp type.");
        }

        if (string.Equals(workNoteTimestampType, "timestamp with time zone", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "The PostgreSQL WorkNotes.Timestamp JSON property must preserve a timezone-unspecified wall-clock value.");
        }

        if (string.Equals(sqliteWorkNoteTimestampType, "timestamp without time zone", StringComparison.OrdinalIgnoreCase)
            || string.Equals(sqliteWorkNoteTimestampType, "timestamp with time zone", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "The SQLite WorkNotes.Timestamp model unexpectedly uses a PostgreSQL timestamp type.");
        }

        Console.WriteLine(
            "Provider model check passed: SQLite and PostgreSQL use separate models; " +
            "KnowledgeArticles is mapped only for PostgreSQL, and its identity, text fields, and unique indexes are valid; " +
            "incident dates and WorkNotes.Timestamp use timestamp without time zone; " +
            "Dataset.ImportedAt uses timestamp with time zone.");
        Console.WriteLine(
            $"WorkNotes.Timestamp is owned by JSON column '{workNotes.TargetEntityType.GetContainerColumnName()}' " +
            $"(jsonb in PostgreSQL); JSON Timestamp mapping is '{workNoteTimestampType}' " +
            $"(SQLite mapping remains '{sqliteWorkNoteTimestampType}').");
        return 0;
    }

    private static void ValidateKnowledgeArticleModel(
        IncidentDbContext sqlite,
        IncidentDbContext postgres)
    {
        var sqliteArticle = sqlite.Model.FindEntityType(typeof(KnowledgeArticle));
        if (sqliteArticle is not null)
        {
            throw new InvalidOperationException("KnowledgeArticle must be excluded from the SQLite EF model.");
        }

        var postgresArticle = postgres.Model.FindEntityType(typeof(KnowledgeArticle))
            ?? throw new InvalidOperationException("KnowledgeArticle is missing from the PostgreSQL EF model.");
        if (!string.Equals(postgresArticle.GetTableName(), "KnowledgeArticles", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("KnowledgeArticle must map to the KnowledgeArticles table.");
        }

        var id = postgresArticle.FindProperty(nameof(KnowledgeArticle.Id))
            ?? throw new InvalidOperationException("KnowledgeArticle.Id is missing from the PostgreSQL EF model.");
        if (id.ClrType != typeof(long)
            || id.IsNullable
            || id.ValueGenerated != ValueGenerated.OnAdd
            || !string.Equals(id.GetRelationalTypeMapping().StoreType, "bigint", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "KnowledgeArticle.Id must be a required bigint generated on add.");
        }

        var primaryKey = postgresArticle.FindPrimaryKey();
        if (primaryKey is null || primaryKey.Properties.Count != 1 || primaryKey.Properties[0] != id)
        {
            throw new InvalidOperationException("KnowledgeArticle.Id must be the primary key.");
        }

        var sourceOrder = postgresArticle.FindProperty(nameof(KnowledgeArticle.SourceOrder))
            ?? throw new InvalidOperationException("KnowledgeArticle.SourceOrder is missing from the PostgreSQL EF model.");
        if (sourceOrder.ClrType != typeof(int) || sourceOrder.IsNullable)
        {
            throw new InvalidOperationException("KnowledgeArticle.SourceOrder must be a required integer.");
        }

        EnsureUniqueIndex(postgresArticle, nameof(KnowledgeArticle.SourceOrder));
        EnsureUniqueIndex(
            postgresArticle,
            nameof(KnowledgeArticle.Number),
            nameof(KnowledgeArticle.Version));

        var textProperties = new[]
        {
            nameof(KnowledgeArticle.Number),
            nameof(KnowledgeArticle.Version),
            nameof(KnowledgeArticle.ShortDescription),
            nameof(KnowledgeArticle.Author),
            nameof(KnowledgeArticle.Category),
            nameof(KnowledgeArticle.Workflow),
            nameof(KnowledgeArticle.UpdatedRaw),
            nameof(KnowledgeArticle.ArticleBody)
        };
        foreach (var propertyName in textProperties)
        {
            var property = postgresArticle.FindProperty(propertyName)
                ?? throw new InvalidOperationException(
                    $"KnowledgeArticle.{propertyName} is missing from the PostgreSQL EF model.");
            if (property.ClrType != typeof(string)
                || property.IsNullable
                || !string.Equals(
                    property.GetRelationalTypeMapping().StoreType,
                    "text",
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"KnowledgeArticle.{propertyName} must be a required PostgreSQL text column.");
            }
        }
    }

    private static void EnsureUniqueIndex(
        Microsoft.EntityFrameworkCore.Metadata.IEntityType entityType,
        params string[] propertyNames)
    {
        var hasIndex = entityType.GetIndexes().Any(index =>
            index.IsUnique
            && index.Properties.Select(property => property.Name)
                .SequenceEqual(propertyNames, StringComparer.Ordinal));
        if (!hasIndex)
        {
            throw new InvalidOperationException(
                $"KnowledgeArticle requires a unique index on ({string.Join(", ", propertyNames)}).");
        }
    }

    private static async Task<int> RunCoreAsync(bool transferRequested)
    {
        var sqlitePath = Environment.GetEnvironmentVariable(SqlitePathEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(sqlitePath))
        {
            throw new InvalidOperationException(
                $"Set {SqlitePathEnvironmentVariable} to the source SQLite database path.");
        }

        sqlitePath = Path.GetFullPath(sqlitePath);
        if (!File.Exists(sqlitePath))
        {
            throw new FileNotFoundException("The source SQLite database was not found.", sqlitePath);
        }

        var postgresConnectionString =
            Environment.GetEnvironmentVariable(PostgresConnectionEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(postgresConnectionString))
        {
            throw new InvalidOperationException(
                $"Set {PostgresConnectionEnvironmentVariable} in the environment. " +
                "The connection string is never read from a source file or printed.");
        }

        var sqliteConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = sqlitePath,
            Mode = SqliteOpenMode.ReadOnly
        }.ToString();

        var sourceOptions = new DbContextOptionsBuilder<IncidentDbContext>()
            .UseSqlite(sqliteConnectionString)
            .Options;

        var targetOptions = new DbContextOptionsBuilder<IncidentDbContext>()
            .UseNpgsql(
                postgresConnectionString,
                options => options.MigrationsAssembly(PostgresMigrationsAssembly))
            .Options;

        await using var source = new IncidentDbContext(sourceOptions);
        await using var target = new IncidentDbContext(targetOptions);

        ValidatePostgresDateTimeMappings(target);
        var sourceData = await ReadAndValidateSourceAsync(source);
        var incidentPrecisionIssues = CountSubMicrosecondIncidentTimestamps(sourceData);
        if (incidentPrecisionIssues > 0)
        {
            Console.WriteLine(
                $"WARNING: {incidentPrecisionIssues} incident timestamp value(s) contain precision " +
                "finer than PostgreSQL's microsecond timestamp resolution.");
        }

        await ValidateTargetSchemaAsync(target);
        var targetCounts = await ReadTargetCountsAsync(target);

        if (!transferRequested)
        {
            if (targetCounts.Values.All(count => count == 0))
            {
                Console.WriteLine(
                    "Validation succeeded. Source counts and relationships are valid; " +
                    "the PostgreSQL application tables are empty.");
                if (incidentPrecisionIssues > 0)
                {
                    Console.WriteLine(
                        "Transfer is blocked until incident timestamp precision is resolved.");
                }
                else
                {
                    Console.WriteLine("The target is ready for an explicitly requested transfer.");
                }

                Console.WriteLine("No data was transferred.");
                return 0;
            }

            if (!CountsMatchExpected(targetCounts))
            {
                throw new InvalidOperationException(
                    "The target is neither empty nor at the expected completed-transfer counts. " +
                    "No data was transferred.");
            }

            await ValidateTargetDataAsync(target, sourceData);
            Console.WriteLine(
                "Validation succeeded. Target row counts, relationships, dates, IDs, and WorkNotes match the source.");
            Console.WriteLine("No data was transferred.");
            return 0;
        }

        if (targetCounts.Values.Any(count => count != 0))
        {
            throw new InvalidOperationException(
                "Transfer requires all five target application tables to be empty. " +
                "No records were inserted or deleted.");
        }

        if (incidentPrecisionIssues > 0)
        {
            throw new InvalidOperationException(
                "Transfer stopped before writing: incident timestamps contain precision finer than " +
                "PostgreSQL's microsecond timestamp resolution. Resolve this precision difference explicitly.");
        }

        await TransferAsync(target, sourceData);
        await ValidateTargetSchemaAsync(target);
        var transferredCounts = await ReadTargetCountsAsync(target);
        if (!CountsMatchExpected(transferredCounts))
        {
            throw new InvalidOperationException("Post-transfer table counts do not match expectations.");
        }

        await ValidateTargetDataAsync(target, sourceData);
        Console.WriteLine(
            "Transfer and post-transfer validation succeeded. IDs, relationships, dates, and WorkNotes match.");
        return 0;
    }

    private static void ValidatePostgresDateTimeMappings(IncidentDbContext target)
    {
        ValidateStoreType<Incident>(target, nameof(Incident.OpenedDate), "timestamp without time zone");
        ValidateStoreType<Incident>(target, nameof(Incident.ClosedDate), "timestamp without time zone");
        ValidateStoreType<Incident>(target, nameof(Incident.UpdatedDate), "timestamp without time zone");
        ValidateStoreType<DatasetInfo>(target, nameof(DatasetInfo.ImportedAt), "timestamp with time zone");
        ValidateStoreType<WorkNoteEntry>(
            target,
            nameof(WorkNoteEntry.Timestamp),
            "timestamp without time zone");
    }

    private static void ValidateStoreType<TEntity>(
        IncidentDbContext context,
        string propertyName,
        string expectedStoreType)
        where TEntity : class
    {
        var entityType = context.Model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException($"Entity '{typeof(TEntity).Name}' is missing from the EF model.");
        var property = entityType.FindProperty(propertyName)
            ?? throw new InvalidOperationException(
                $"Property '{typeof(TEntity).Name}.{propertyName}' is missing from the EF model.");
        var actualStoreType = property.GetRelationalTypeMapping().StoreType;
        if (!string.Equals(actualStoreType, expectedStoreType, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"PostgreSQL model maps '{typeof(TEntity).Name}.{propertyName}' to '{actualStoreType}', " +
                $"expected '{expectedStoreType}'. No database access or transfer has occurred.");
        }
    }

    private static async Task<SourceData> ReadAndValidateSourceAsync(IncidentDbContext source)
    {
        var incidents = await source.Incidents.AsNoTracking().ToListAsync();
        var datasets = await source.Datasets.AsNoTracking().ToListAsync();
        var modules = await source.SupportModules.AsNoTracking().ToListAsync();
        var sections = await source.SupportKnowledgeSections.AsNoTracking().ToListAsync();
        var items = await source.SupportKnowledgeItems.AsNoTracking().ToListAsync();

        EnsureCount(nameof(incidents), incidents.Count, ExpectedIncidentCount);
        EnsureCount(nameof(datasets), datasets.Count, ExpectedDatasetCount);
        EnsureCount(nameof(modules), modules.Count, ExpectedModuleCount);
        EnsureCount(nameof(sections), sections.Count, ExpectedSectionCount);
        EnsureCount(nameof(items), items.Count, ExpectedKnowledgeItemCount);

        foreach (var incident in incidents)
        {
            incident.OpenedDate = DateTime.SpecifyKind(incident.OpenedDate, DateTimeKind.Unspecified);
            incident.ClosedDate = SpecifyKind(incident.ClosedDate, DateTimeKind.Unspecified);
            incident.UpdatedDate = SpecifyKind(incident.UpdatedDate, DateTimeKind.Unspecified);
            foreach (var note in incident.WorkNotes)
            {
                note.Timestamp = DateTime.SpecifyKind(note.Timestamp, DateTimeKind.Unspecified);
            }
        }

        foreach (var dataset in datasets)
        {
            dataset.ImportedAt = NormalizeImportedAt(dataset.ImportedAt);
        }

        var workNoteCount = incidents.Sum(incident => incident.WorkNotes.Count);
        EnsureCount("WorkNotes entries", workNoteCount, ExpectedWorkNoteCount);
        await EnsureSqliteIntegrityAsync(source);
        await EnsureSqliteForeignKeysAreValidAsync(source);

        Console.WriteLine(
            $"Source verified: {incidents.Count} incidents, {datasets.Count} dataset, " +
            $"{modules.Count} modules, {sections.Count} sections, {items.Count} items, " +
            $"{workNoteCount} WorkNotes entries.");

        return new SourceData(incidents, datasets, modules, sections, items, workNoteCount);
    }

    private static DateTime? SpecifyKind(DateTime? value, DateTimeKind kind)
        => value.HasValue ? DateTime.SpecifyKind(value.Value, kind) : null;

    private static DateTime NormalizeImportedAt(DateTime value)
    {
        var utcValue = DateTime.SpecifyKind(value, DateTimeKind.Utc);
        var microsecondTicks = utcValue.Ticks - (utcValue.Ticks % 10);
        return new DateTime(microsecondTicks, DateTimeKind.Utc);
    }

    private static async Task EnsureSqliteIntegrityAsync(IncidentDbContext source)
    {
        await source.Database.OpenConnectionAsync();
        await using var command = source.Database.GetDbConnection().CreateCommand();
        command.CommandText = "PRAGMA integrity_check;";
        var result = Convert.ToString(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
        if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"SQLite integrity_check failed: {result}");
        }
    }

    private static async Task EnsureSqliteForeignKeysAreValidAsync(IncidentDbContext source)
    {
        await source.Database.OpenConnectionAsync();
        await using var command = source.Database.GetDbConnection().CreateCommand();
        command.CommandText = "PRAGMA foreign_key_check;";
        await using var reader = await command.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            throw new InvalidOperationException(
                $"SQLite foreign_key_check found a violation in table '{reader.GetString(0)}'.");
        }
    }

    private static async Task ValidateTargetSchemaAsync(IncidentDbContext target)
    {
        await target.Database.OpenConnectionAsync();

        foreach (var (tableName, _) in ExpectedCounts)
        {
            await using var command = CreateCommand(
                target,
                "SELECT to_regclass(@relation_name) IS NOT NULL;");
            AddParameter(command, "relation_name", $"public.\"{tableName}\"");
            if (!Convert.ToBoolean(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture))
            {
                throw new InvalidOperationException(
                    $"Required PostgreSQL table public.\"{tableName}\" does not exist.");
            }
        }

        await using (var historyTableCommand = CreateCommand(
                         target,
                         "SELECT to_regclass(@relation_name) IS NOT NULL;"))
        {
            AddParameter(historyTableCommand, "relation_name", "public.\"__EFMigrationsHistory\"");
            if (!Convert.ToBoolean(
                    await historyTableCommand.ExecuteScalarAsync(),
                    CultureInfo.InvariantCulture))
            {
                throw new InvalidOperationException(
                    "The PostgreSQL EF migrations history table does not exist.");
            }
        }

        await using var migrationCommand = CreateCommand(target, """
            SELECT EXISTS (
                SELECT 1
                FROM public."__EFMigrationsHistory"
                WHERE "MigrationId" = @migration_id
            );
            """);
        AddParameter(migrationCommand, "migration_id", InitialMigrationId);
        if (!Convert.ToBoolean(await migrationCommand.ExecuteScalarAsync(), CultureInfo.InvariantCulture))
        {
            throw new InvalidOperationException(
                $"PostgreSQL migration '{InitialMigrationId}' is not recorded as applied.");
        }
    }

    private static async Task<Dictionary<string, long>> ReadTargetCountsAsync(IncidentDbContext target)
    {
        var counts = new Dictionary<string, long>(StringComparer.Ordinal);

        foreach (var (tableName, _) in ExpectedCounts)
        {
            await using var command = CreateCommand(
                target,
                $"SELECT COUNT(*) FROM public.\"{tableName}\";");
            counts[tableName] = Convert.ToInt64(
                await command.ExecuteScalarAsync(),
                CultureInfo.InvariantCulture);
        }

        return counts;
    }

    private static bool CountsMatchExpected(IReadOnlyDictionary<string, long> counts)
        => ExpectedCounts.All(expected =>
            counts.TryGetValue(expected.Name, out var actual) && actual == expected.ExpectedCount);

    private static async Task TransferAsync(IncidentDbContext target, SourceData sourceData)
    {
        await using var transaction = await target.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var countsBeforeInsert = await ReadTargetCountsAsync(target);
        if (countsBeforeInsert.Values.Any(count => count != 0))
        {
            throw new InvalidOperationException(
                "Target tables changed before the transfer transaction began. No records were inserted.");
        }

        target.SupportModules.AddRange(sourceData.Modules);
        await SaveChangesWithDiagnosticsAsync(target, "SupportModules");

        target.SupportKnowledgeSections.AddRange(sourceData.Sections);
        await SaveChangesWithDiagnosticsAsync(target, "SupportKnowledgeSections");

        target.SupportKnowledgeItems.AddRange(sourceData.Items);
        await SaveChangesWithDiagnosticsAsync(target, "SupportKnowledgeItems");

        target.Datasets.AddRange(sourceData.Datasets);
        await SaveChangesWithDiagnosticsAsync(target, "Datasets");

        target.Incidents.AddRange(sourceData.Incidents);
        await SaveChangesWithDiagnosticsAsync(target, "Incidents");

        var insertedCounts = await ReadTargetCountsAsync(target);
        if (!CountsMatchExpected(insertedCounts))
        {
            throw new InvalidOperationException("In-transaction table counts do not match expectations.");
        }

        await ValidateTargetDataAsync(target, sourceData);
        await ResetIdentitySequencesAsync(target);
        await transaction.CommitAsync();
    }

    private static async Task SaveChangesWithDiagnosticsAsync(
        IncidentDbContext target,
        string stage)
    {
        try
        {
            await target.SaveChangesAsync();
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(
                $"SaveChangesAsync failed during {stage} ({exception.GetType().Name}). " +
                "DateTime binding metadata follows; values and record content are omitted.");

            var diagnostics = new List<DateTimeDiagnostic>();
            foreach (var entry in target.ChangeTracker.Entries()
                         .Where(entry => entry.State is EntityState.Added or EntityState.Modified))
            {
                foreach (var property in entry.Properties)
                {
                    var clrType = Nullable.GetUnderlyingType(property.Metadata.ClrType)
                        ?? property.Metadata.ClrType;
                    if (clrType != typeof(DateTime))
                    {
                        continue;
                    }

                    var kind = property.CurrentValue is DateTime value
                        ? value.Kind.ToString()
                        : "null";
                    var storeType = property.Metadata.GetRelationalTypeMapping().StoreType;
                    diagnostics.Add(new DateTimeDiagnostic(
                        entry.Metadata.ClrType.Name,
                        property.Metadata.Name,
                        kind,
                        storeType));
                }
            }

            foreach (var diagnostic in diagnostics.GroupBy(item => item))
            {
                Console.Error.WriteLine(
                    $"Entity={diagnostic.Key.EntityType}; Property={diagnostic.Key.Property}; " +
                    $"DateTime.Kind={diagnostic.Key.Kind}; " +
                    $"ExpectedPostgreSQLType={diagnostic.Key.StoreType}; TrackedCount={diagnostic.Count()}");
            }

            if (diagnostics.Count == 0)
            {
                Console.Error.WriteLine("No tracked DateTime properties were available for diagnosis.");
            }

            throw;
        }
    }

    private static async Task ResetIdentitySequencesAsync(IncidentDbContext target)
    {
        foreach (var tableName in IdentityTables)
        {
            var sql = $"""
                SELECT setval(
                    pg_get_serial_sequence('public."{tableName}"', 'Id'),
                    COALESCE(MAX("Id"), 1),
                    COUNT(*) > 0
                )
                FROM public."{tableName}";
                """;
            await target.Database.ExecuteSqlRawAsync(sql);
        }
    }

    private static async Task ValidateTargetDataAsync(IncidentDbContext target, SourceData sourceData)
    {
        var incidents = await target.Incidents.AsNoTracking().ToListAsync();
        var datasets = await target.Datasets.AsNoTracking().ToListAsync();
        var modules = await target.SupportModules.AsNoTracking().ToListAsync();
        var sections = await target.SupportKnowledgeSections.AsNoTracking().ToListAsync();
        var items = await target.SupportKnowledgeItems.AsNoTracking().ToListAsync();

        if (SerializeIncidents(incidents) != SerializeIncidents(sourceData.Incidents))
        {
            throw new InvalidOperationException(
                "Target incident IDs, values, date/time ticks, or WorkNotes differ from the source.");
        }

        if (SerializeDatasets(datasets) != SerializeDatasets(sourceData.Datasets))
        {
            throw new InvalidOperationException(
                "Target dataset metadata or ImportedAt values differ from the source.");
        }

        if (SerializeModules(modules) != SerializeModules(sourceData.Modules)
            || SerializeSections(sections) != SerializeSections(sourceData.Sections)
            || SerializeItems(items) != SerializeItems(sourceData.Items))
        {
            throw new InvalidOperationException(
                "Target support knowledge IDs or values differ from the source.");
        }

        var targetWorkNoteCount = incidents.Sum(incident => incident.WorkNotes.Count);
        EnsureCount("Target WorkNotes entries", targetWorkNoteCount, sourceData.WorkNoteCount);
        await EnsurePostgresForeignKeysAreValidAsync(target);
    }

    private static string SerializeIncidents(IEnumerable<Incident> incidents)
        => JsonSerializer.Serialize(incidents.OrderBy(incident => incident.Id).Select(incident => new
        {
            incident.Id,
            incident.IncidentNumber,
            incident.ShortDescription,
            incident.BusinessCategory,
            incident.ResolutionCategory,
            incident.AssignmentGroup,
            incident.OpenedBy,
            incident.Priority,
            incident.Status,
            OpenedDateTicks = incident.OpenedDate.Ticks,
            ClosedDateTicks = Ticks(incident.ClosedDate),
            incident.IsCritical,
            incident.IsReopened,
            incident.ResolutionNotes,
            incident.ClosureNotes,
            WorkNotes = incident.WorkNotes.Select(note => new
            {
                TimestampTicks = note.Timestamp.Ticks,
                note.Author,
                note.Entry,
                note.Kind
            }),
            incident.AutomationScore,
            incident.ClusterId,
            incident.SimilarityCluster,
            incident.RcaPattern,
            incident.EffortHours,
            incident.ResolutionHours,
            UpdatedDateTicks = Ticks(incident.UpdatedDate)
        }));

    private static string SerializeDatasets(IEnumerable<DatasetInfo> datasets)
        => JsonSerializer.Serialize(datasets.OrderBy(dataset => dataset.Id).Select(dataset => new
        {
            dataset.Id,
            dataset.Name,
            dataset.Source,
            dataset.FileName,
            ImportedAtMicroseconds = dataset.ImportedAt.Ticks / 10,
            ImportedAtKind = dataset.ImportedAt.Kind,
            dataset.IncidentCount
        }));

    private static string SerializeModules(IEnumerable<SupportModuleKnowledge> modules)
        => JsonSerializer.Serialize(modules.OrderBy(module => module.Id).Select(module => new
        {
            module.Id,
            module.Key,
            module.Name,
            module.Purpose,
            module.ArchitectureSummary,
            module.ExecutiveSummary
        }));

    private static string SerializeSections(IEnumerable<SupportKnowledgeSection> sections)
        => JsonSerializer.Serialize(sections.OrderBy(section => section.Id).Select(section => new
        {
            section.Id,
            section.ModuleId,
            section.Key,
            section.Title,
            section.Status,
            section.DisplayOrder
        }));

    private static string SerializeItems(IEnumerable<SupportKnowledgeItem> items)
        => JsonSerializer.Serialize(items.OrderBy(item => item.Id).Select(item => new
        {
            item.Id,
            item.SectionId,
            item.Title,
            item.Description,
            item.BusinessValue,
            item.DisplayOrder
        }));

    private static long? Ticks(DateTime? value) => value?.Ticks;

    private static int CountSubMicrosecondIncidentTimestamps(SourceData data)
    {
        var count = 0;
        foreach (var incident in data.Incidents)
        {
            count += HasSubMicrosecondPrecision(incident.OpenedDate) ? 1 : 0;
            count += HasSubMicrosecondPrecision(incident.ClosedDate) ? 1 : 0;
            count += HasSubMicrosecondPrecision(incident.UpdatedDate) ? 1 : 0;
        }

        return count;
    }

    private static bool HasSubMicrosecondPrecision(DateTime? value)
        => value.HasValue && value.Value.Ticks % 10 != 0;

    private static async Task EnsurePostgresForeignKeysAreValidAsync(IncidentDbContext target)
    {
        var checks = new[]
        {
            """
            SELECT COUNT(*)
            FROM public."SupportKnowledgeSections" AS section
            LEFT JOIN public."SupportModules" AS module ON module."Id" = section."ModuleId"
            WHERE module."Id" IS NULL;
            """,
            """
            SELECT COUNT(*)
            FROM public."SupportKnowledgeItems" AS item
            LEFT JOIN public."SupportKnowledgeSections" AS section ON section."Id" = item."SectionId"
            WHERE section."Id" IS NULL;
            """
        };

        foreach (var sql in checks)
        {
            await using var command = CreateCommand(target, sql);
            var orphanCount = Convert.ToInt64(
                await command.ExecuteScalarAsync(),
                CultureInfo.InvariantCulture);
            if (orphanCount != 0)
            {
                throw new InvalidOperationException(
                    $"PostgreSQL foreign-key validation found {orphanCount} orphaned row(s).");
            }
        }
    }

    private static DbCommand CreateCommand(IncidentDbContext context, string commandText)
    {
        var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = commandText;
        command.Transaction = context.Database.CurrentTransaction?.GetDbTransaction();
        return command;
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    private static void EnsureCount(string name, long actual, long expected)
    {
        if (actual != expected)
        {
            throw new InvalidOperationException(
                $"Unexpected {name} count: expected {expected}, found {actual}.");
        }
    }

    private sealed record SourceData(
        List<Incident> Incidents,
        List<DatasetInfo> Datasets,
        List<SupportModuleKnowledge> Modules,
        List<SupportKnowledgeSection> Sections,
        List<SupportKnowledgeItem> Items,
        int WorkNoteCount);

    private sealed record DateTimeDiagnostic(
        string EntityType,
        string Property,
        string Kind,
        string StoreType);
}
