using IncidentIntelligence.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace IncidentIntelligence.Infrastructure.Persistence;

public class IncidentDbContext : DbContext
{
    public IncidentDbContext(DbContextOptions<IncidentDbContext> options) : base(options) { }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.ReplaceService<IModelCacheKeyFactory, ProviderAwareModelCacheKeyFactory>();
    }

    public DbSet<Incident> Incidents => Set<Incident>();

    public DbSet<DatasetInfo> Datasets => Set<DatasetInfo>();

    public DbSet<SupportModuleKnowledge> SupportModules => Set<SupportModuleKnowledge>();

    public DbSet<SupportKnowledgeSection> SupportKnowledgeSections => Set<SupportKnowledgeSection>();

    public DbSet<SupportKnowledgeItem> SupportKnowledgeItems => Set<SupportKnowledgeItem>();

    public DbSet<KnowledgeArticle> KnowledgeArticles => Set<KnowledgeArticle>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var incident = modelBuilder.Entity<Incident>();

        incident.ToTable("Incidents");
        incident.HasKey(i => i.Id);
        incident.Property(i => i.IncidentNumber).IsRequired().HasMaxLength(32);
        incident.HasIndex(i => i.IncidentNumber).IsUnique();
        incident.Property(i => i.ShortDescription).HasMaxLength(512);
        incident.Property(i => i.BusinessCategory).HasMaxLength(128);
        incident.Property(i => i.ResolutionCategory).HasMaxLength(128);
        incident.Property(i => i.AssignmentGroup).HasMaxLength(128);
        incident.Property(i => i.OpenedBy).HasMaxLength(128);
        incident.Property(i => i.SimilarityCluster).HasMaxLength(128);
        incident.Property(i => i.RcaPattern).HasMaxLength(256);
        incident.Property(i => i.Priority).HasConversion<int>();
        incident.Property(i => i.Status).HasConversion<int>();

        var isPostgres = Database.ProviderName == "Npgsql.EntityFrameworkCore.PostgreSQL";
        if (isPostgres)
        {
            incident.Property(i => i.OpenedDate).HasColumnType("timestamp without time zone");
            incident.Property(i => i.ClosedDate).HasColumnType("timestamp without time zone");
            incident.Property(i => i.UpdatedDate).HasColumnType("timestamp without time zone");
        }

        incident.OwnsMany(i => i.WorkNotes, b =>
        {
            b.ToJson();
            if (isPostgres)
            {
                b.Property(note => note.Timestamp).HasColumnType("timestamp without time zone");
            }
        });

        var dataset = modelBuilder.Entity<DatasetInfo>();
        dataset.ToTable("Datasets");
        dataset.HasKey(d => d.Id);
        dataset.Property(d => d.Name).HasMaxLength(256);
        dataset.Property(d => d.Source).HasMaxLength(64);
        dataset.Property(d => d.FileName).HasMaxLength(256);

        var supportModule = modelBuilder.Entity<SupportModuleKnowledge>();
        supportModule.ToTable("SupportModules");
        supportModule.HasKey(module => module.Id);
        supportModule.HasIndex(module => module.Key).IsUnique();
        supportModule.Property(module => module.Key).IsRequired().HasMaxLength(80);
        supportModule.Property(module => module.Name).IsRequired().HasMaxLength(128);
        supportModule.Property(module => module.Purpose).HasMaxLength(2000);
        supportModule.Property(module => module.ArchitectureSummary).HasMaxLength(4000);
        supportModule.Property(module => module.ExecutiveSummary).HasMaxLength(4000);
        supportModule.HasMany(module => module.Sections)
            .WithOne(section => section.Module)
            .HasForeignKey(section => section.ModuleId)
            .OnDelete(DeleteBehavior.Cascade);

        var knowledgeSection = modelBuilder.Entity<SupportKnowledgeSection>();
        knowledgeSection.ToTable("SupportKnowledgeSections");
        knowledgeSection.HasKey(section => section.Id);
        knowledgeSection.HasIndex(section => new { section.ModuleId, section.Key }).IsUnique();
        knowledgeSection.Property(section => section.Key).IsRequired().HasMaxLength(80);
        knowledgeSection.Property(section => section.Title).IsRequired().HasMaxLength(128);
        knowledgeSection.Property(section => section.Status).IsRequired().HasMaxLength(48);
        knowledgeSection.HasMany(section => section.Items)
            .WithOne(item => item.Section)
            .HasForeignKey(item => item.SectionId)
            .OnDelete(DeleteBehavior.Cascade);

        var knowledgeItem = modelBuilder.Entity<SupportKnowledgeItem>();
        knowledgeItem.ToTable("SupportKnowledgeItems");
        knowledgeItem.HasKey(item => item.Id);
        knowledgeItem.Property(item => item.Title).IsRequired().HasMaxLength(512);
        knowledgeItem.Property(item => item.Description).HasMaxLength(4000);
        knowledgeItem.Property(item => item.BusinessValue).HasMaxLength(2000);

        if (isPostgres)
        {
            var knowledgeArticle = modelBuilder.Entity<KnowledgeArticle>();
            knowledgeArticle.ToTable("KnowledgeArticles");
            knowledgeArticle.HasKey(article => article.Id);
            knowledgeArticle.Property(article => article.Id).ValueGeneratedOnAdd();
            knowledgeArticle.HasIndex(article => article.SourceOrder).IsUnique();
            knowledgeArticle.HasIndex(article => new { article.Number, article.Version }).IsUnique();

            knowledgeArticle.Property(article => article.SourceOrder).IsRequired();
            knowledgeArticle.Property(article => article.Number).IsRequired().HasColumnType("text");
            knowledgeArticle.Property(article => article.Version).IsRequired().HasColumnType("text");
            knowledgeArticle.Property(article => article.ShortDescription).IsRequired().HasColumnType("text");
            knowledgeArticle.Property(article => article.Author).IsRequired().HasColumnType("text");
            knowledgeArticle.Property(article => article.Category).IsRequired().HasColumnType("text");
            knowledgeArticle.Property(article => article.Workflow).IsRequired().HasColumnType("text");
            knowledgeArticle.Property(article => article.UpdatedRaw).IsRequired().HasColumnType("text");
            knowledgeArticle.Property(article => article.ArticleBody).IsRequired().HasColumnType("text");
        }
        else
        {
            modelBuilder.Ignore<KnowledgeArticle>();
        }

        base.OnModelCreating(modelBuilder);
    }
}
