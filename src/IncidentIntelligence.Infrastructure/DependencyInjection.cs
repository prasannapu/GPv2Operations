using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Infrastructure.Import;
using IncidentIntelligence.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IncidentIntelligence.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string databaseProvider,
        string connectionString)
    {
        services.AddDbContext<IncidentDbContext>(options =>
        {
            switch (databaseProvider)
            {
                case "Sqlite":
                    options.UseSqlite(connectionString);
                    break;
                case "Postgres":
                    options.UseNpgsql(
                        connectionString,
                        npgsql => npgsql.MigrationsAssembly("IncidentIntelligence.PostgresMigrations"));
                    break;
                default:
                    throw new InvalidOperationException(
                        $"Unsupported database provider: {databaseProvider}");
            }
        });
        services.AddScoped<IIncidentRepository, IncidentRepository>();
        services.AddScoped<IKnowledgeArticleRepository, KnowledgeArticleRepository>();
        services.AddScoped<ISupportKnowledgeRepository, SupportKnowledgeRepository>();

        services.AddSingleton<CsvIncidentFileReader>();
        services.AddSingleton<XlsxIncidentFileReader>();
        services.AddSingleton<IIncidentFileReader>(sp => new CompositeIncidentFileReader(new IIncidentFileReader[]
        {
            sp.GetRequiredService<CsvIncidentFileReader>(),
            sp.GetRequiredService<XlsxIncidentFileReader>()
        }));

        services.AddScoped<IncidentDbInitializer>();
        return services;
    }
}

/// <summary>Ensures the SQLite schema exists. Actual data loading is handled by IDatasetService.</summary>
public class IncidentDbInitializer
{
    private readonly IncidentDbContext _context;

    public IncidentDbInitializer(IncidentDbContext context) => _context = context;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        switch (_context.Database.ProviderName)
        {
            case "Microsoft.EntityFrameworkCore.Sqlite":
                await _context.Database.EnsureCreatedAsync(cancellationToken);
                await _context.Database.ExecuteSqlRawAsync("""
                    CREATE TABLE IF NOT EXISTS SupportModules (
                        Id INTEGER NOT NULL CONSTRAINT PK_SupportModules PRIMARY KEY AUTOINCREMENT,
                        Key TEXT NOT NULL,
                        Name TEXT NOT NULL,
                        Purpose TEXT NOT NULL,
                        ArchitectureSummary TEXT NOT NULL,
                        ExecutiveSummary TEXT NOT NULL
                    );
                    CREATE UNIQUE INDEX IF NOT EXISTS IX_SupportModules_Key ON SupportModules (Key);
                    CREATE TABLE IF NOT EXISTS SupportKnowledgeSections (
                        Id INTEGER NOT NULL CONSTRAINT PK_SupportKnowledgeSections PRIMARY KEY AUTOINCREMENT,
                        ModuleId INTEGER NOT NULL,
                        Key TEXT NOT NULL,
                        Title TEXT NOT NULL,
                        Status TEXT NOT NULL,
                        DisplayOrder INTEGER NOT NULL,
                        CONSTRAINT FK_SupportKnowledgeSections_SupportModules_ModuleId
                            FOREIGN KEY (ModuleId) REFERENCES SupportModules (Id) ON DELETE CASCADE
                    );
                    CREATE UNIQUE INDEX IF NOT EXISTS IX_SupportKnowledgeSections_ModuleId_Key
                        ON SupportKnowledgeSections (ModuleId, Key);
                    CREATE TABLE IF NOT EXISTS SupportKnowledgeItems (
                        Id INTEGER NOT NULL CONSTRAINT PK_SupportKnowledgeItems PRIMARY KEY AUTOINCREMENT,
                        SectionId INTEGER NOT NULL,
                        Title TEXT NOT NULL,
                        Description TEXT NOT NULL,
                        BusinessValue TEXT NOT NULL,
                        DisplayOrder INTEGER NOT NULL,
                        CONSTRAINT FK_SupportKnowledgeItems_SupportKnowledgeSections_SectionId
                            FOREIGN KEY (SectionId) REFERENCES SupportKnowledgeSections (Id) ON DELETE CASCADE
                    );
                    CREATE INDEX IF NOT EXISTS IX_SupportKnowledgeItems_SectionId_DisplayOrder
                        ON SupportKnowledgeItems (SectionId, DisplayOrder);
                    """, cancellationToken);
                break;

            case "Npgsql.EntityFrameworkCore.PostgreSQL":
                break;

            default:
                throw new InvalidOperationException(
                    $"Unsupported database provider: {_context.Database.ProviderName ?? "<unknown>"}");
        }

        var knowledge = new SupportKnowledgeRepository(_context);
        await knowledge.SeedDefaultsAsync(cancellationToken);
    }
}
