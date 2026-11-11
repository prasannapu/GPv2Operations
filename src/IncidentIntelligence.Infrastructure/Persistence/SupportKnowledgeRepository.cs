using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Application.Analysis;
using IncidentIntelligence.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace IncidentIntelligence.Infrastructure.Persistence;

public sealed class SupportKnowledgeRepository : ISupportKnowledgeRepository
{
    private readonly IncidentDbContext _context;

    public SupportKnowledgeRepository(IncidentDbContext context) => _context = context;

    public async Task<IReadOnlyList<SupportModuleKnowledge>> GetAllAsync(CancellationToken cancellationToken = default)
        => await _context.SupportModules
            .AsNoTracking()
            .AsSplitQuery()
            .Include(module => module.Sections.OrderBy(section => section.DisplayOrder))
            .ThenInclude(section => section.Items.OrderBy(item => item.DisplayOrder))
            .OrderBy(module => module.Name)
            .ToListAsync(cancellationToken);

    public async Task SeedDefaultsAsync(CancellationToken cancellationToken = default)
    {
        var defaults = SupportKnowledgeCatalog.CreateDefaults();
        var existingKeys = await _context.SupportModules
            .Select(module => module.Key)
            .ToListAsync(cancellationToken);
        var newModules = defaults
            .Where(module => !existingKeys.Contains(module.Key, StringComparer.OrdinalIgnoreCase))
            .ToArray();

        if (newModules.Length > 0)
            await _context.SupportModules.AddRangeAsync(newModules, cancellationToken);

        var serviceTickets = await _context.SupportModules
            .Include(module => module.Sections)
            .ThenInclude(section => section.Items)
            .SingleOrDefaultAsync(module => module.Key == "service-tickets", cancellationToken);
        var userManagement = await _context.SupportModules
            .Include(module => module.Sections)
            .ThenInclude(section => section.Items)
            .SingleOrDefaultAsync(module => module.Key == "user-management", cancellationToken);
        var seededServiceTickets = defaults.Single(module => module.Key == "service-tickets");
        var seededUserManagement = defaults.Single(module => module.Key == "user-management");
        var serviceTicketsAreEmpty = serviceTickets is not null
            && serviceTickets.Sections.All(section => section.Status == "Not documented" && section.Items.Count == 0);
        var knowledgeChanged = false;

        if (serviceTickets is not null)
        {
            if (serviceTicketsAreEmpty)
            {
                serviceTickets.Purpose = seededServiceTickets.Purpose;
                serviceTickets.ArchitectureSummary = seededServiceTickets.ArchitectureSummary;
                serviceTickets.ExecutiveSummary = seededServiceTickets.ExecutiveSummary;
                knowledgeChanged = true;
            }

            foreach (var seededSection in seededServiceTickets.Sections)
            {
                var section = serviceTickets.Sections.FirstOrDefault(item => item.Key == seededSection.Key);
                if (section is null)
                {
                    serviceTickets.Sections.Add(CloneSection(seededSection));
                    knowledgeChanged = true;
                    continue;
                }

                if (section.Status != "Not documented" || section.Items.Count > 0)
                    continue;

                section.Title = seededSection.Title;
                section.Status = seededSection.Status;
                section.DisplayOrder = seededSection.DisplayOrder;
                if (seededSection.Items.Count > 0)
                {
                    foreach (var item in seededSection.Items)
                        section.Items.Add(CloneItem(item));
                    knowledgeChanged = true;
                }
            }
        }

        knowledgeChanged |= SyncSeededChecks(userManagement, seededUserManagement);
        knowledgeChanged |= SyncSeededChecks(serviceTickets, seededServiceTickets);
        knowledgeChanged |= EnsureSeededItem(
            userManagement,
            seededUserManagement,
            "support-checks",
            "L2: Verify Approve Additional Charge permission sync to InSite");
        knowledgeChanged |= EnsureSeededItem(
            userManagement,
            seededUserManagement,
            "documented-incident-patterns",
            "Approve Additional Charge permission missing in InSite after migration, causing unnecessary Remote Hands approval requests");
        knowledgeChanged |= EnsureSeededItem(
            userManagement,
            seededUserManagement,
            "automation-opportunities",
            "Remote Hands Permission Reconciliation");

        if (newModules.Length > 0 || knowledgeChanged)
            await _context.SaveChangesAsync(cancellationToken);
    }

    private static bool SyncSeededChecks(
        SupportModuleKnowledge? existing,
        SupportModuleKnowledge seeded)
    {
        if (existing is null) return false;
        var existingSection = existing.Sections.FirstOrDefault(section => section.Key == "support-checks");
        var seededSection = seeded.Sections.First(section => section.Key == "support-checks");
        if (existingSection is null || existingSection.Status != "Documented") return false;

        var existingItems = existingSection.Items.OrderBy(item => item.DisplayOrder).ToArray();
        var seededItems = seededSection.Items.OrderBy(item => item.DisplayOrder).ToArray();
        var isCurrent = existingItems.Length == seededItems.Length
                        && existingItems.Zip(seededItems).All(pair =>
                            pair.First.Title == pair.Second.Title
                            && pair.First.Description == pair.Second.Description
                            && pair.First.BusinessValue == pair.Second.BusinessValue);
        if (isCurrent) return false;

        var isLegacySeed = existingItems.Length == 9
                           && existingItems.All(item =>
                               string.IsNullOrWhiteSpace(item.Description)
                               && string.IsNullOrWhiteSpace(item.BusinessValue)
                               && (item.Title.StartsWith("L1:", StringComparison.OrdinalIgnoreCase)
                                   || item.Title.StartsWith("L2:", StringComparison.OrdinalIgnoreCase)));
        if (!isLegacySeed) return false;

        existingSection.Items.Clear();
        foreach (var item in seededItems)
            existingSection.Items.Add(CloneItem(item));
        return true;
    }

    private static bool EnsureSeededItem(
        SupportModuleKnowledge? existing,
        SupportModuleKnowledge seeded,
        string sectionKey,
        string itemTitle)
    {
        if (existing is null) return false;
        var existingSection = existing.Sections.FirstOrDefault(section => section.Key == sectionKey);
        var seededSection = seeded.Sections.FirstOrDefault(section => section.Key == sectionKey);
        var seededItem = seededSection?.Items.FirstOrDefault(item =>
            string.Equals(item.Title, itemTitle, StringComparison.OrdinalIgnoreCase));
        if (existingSection is null || existingSection.Status == "Not documented" || seededItem is null)
            return false;

        if (existingSection.Items.Any(item =>
                string.Equals(item.Title, itemTitle, StringComparison.OrdinalIgnoreCase)))
            return false;

        existingSection.Items.Add(CloneItem(seededItem));
        return true;
    }

    private static SupportKnowledgeSection CloneSection(SupportKnowledgeSection source)
        => new()
        {
            Key = source.Key,
            Title = source.Title,
            Status = source.Status,
            DisplayOrder = source.DisplayOrder,
            Items = source.Items.Select(CloneItem).ToList()
        };

    private static SupportKnowledgeItem CloneItem(SupportKnowledgeItem source)
        => new()
        {
            Title = source.Title,
            Description = source.Description,
            BusinessValue = source.BusinessValue,
            DisplayOrder = source.DisplayOrder
        };
}