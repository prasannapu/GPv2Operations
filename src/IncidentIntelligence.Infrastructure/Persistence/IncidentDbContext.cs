using IncidentIntelligence.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace IncidentIntelligence.Infrastructure.Persistence;

public class IncidentDbContext : DbContext
{
    public IncidentDbContext(DbContextOptions<IncidentDbContext> options) : base(options) { }

    public DbSet<Incident> Incidents => Set<Incident>();

    public DbSet<DatasetInfo> Datasets => Set<DatasetInfo>();

    public DbSet<SupportModuleKnowledge> SupportModules => Set<SupportModuleKnowledge>();

    public DbSet<SupportKnowledgeSection> SupportKnowledgeSections => Set<SupportKnowledgeSection>();

    public DbSet<SupportKnowledgeItem> SupportKnowledgeItems => Set<SupportKnowledgeItem>();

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

        incident.OwnsMany(i => i.WorkNotes, b =>
        {
            b.ToJson();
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

        base.OnModelCreating(modelBuilder);
    }
}
