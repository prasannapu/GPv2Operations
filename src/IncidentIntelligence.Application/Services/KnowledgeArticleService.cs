using System.Text.RegularExpressions;
using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Application.Models;
using IncidentIntelligence.Domain.Entities;

namespace IncidentIntelligence.Application.Services;

public sealed class KnowledgeArticleService(
    IKnowledgeArticleRepository repository,
    IInvestigationPlaybookLibrary playbooks) : IKnowledgeArticleService
{
    private static readonly Regex NumberPattern = new(
        @"^KB\d{7}$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex VersionPattern = new(
        @"^\d+(?:\.\d+)*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public async Task<KnowledgeArticleLookup?> GetByReferenceAsync(
        string number,
        string? version,
        CancellationToken cancellationToken = default)
    {
        var normalizedNumber = number.Trim().ToUpperInvariant();
        if (!NumberPattern.IsMatch(normalizedNumber))
            return null;

        var normalizedVersion = string.IsNullOrWhiteSpace(version) ? null : version.Trim();
        if (normalizedVersion is not null && !VersionPattern.IsMatch(normalizedVersion))
            return null;

        var articles = await repository.GetByNumberAsync(normalizedNumber, cancellationToken);
        var article = normalizedVersion is null
            ? SelectLatestVersion(articles)
            : articles.SingleOrDefault(candidate =>
                string.Equals(candidate.Version, normalizedVersion, StringComparison.OrdinalIgnoreCase));
        if (article is null)
            return null;

        var playbookKey = string.IsNullOrWhiteSpace(article.Version)
            ? article.Number
            : $"{article.Number}-{article.Version}";
        var playbook = playbooks.FindGuidedPlaybook(playbookKey);
        var unavailableReason = playbook is not null
            ? null
            : !string.Equals(article.Workflow, "Published", StringComparison.OrdinalIgnoreCase)
                ? "This KB is not published and cannot be used as verified guidance or start a guided investigation."
                : "This article does not have at least two meaningful investigation steps.";
        var details = new KnowledgeArticleDetailsDto(
            article.Number,
            article.Version,
            article.ShortDescription,
            article.Workflow,
            article.Category,
            article.Author,
            article.UpdatedRaw,
            article.ArticleBody,
            playbook is not null,
            playbook?.Title,
            unavailableReason);

        return new KnowledgeArticleLookup(details, playbook?.Key);
    }

    private static KnowledgeArticle? SelectLatestVersion(
        IReadOnlyList<KnowledgeArticle> articles)
        => articles
            .OrderByDescending(article => article.Version, Comparer<string>.Create(CompareVersions))
            .ThenByDescending(article => article.SourceOrder)
            .FirstOrDefault();

    private static int CompareVersions(string left, string right)
    {
        var leftIsNumeric = Version.TryParse(left, out var leftVersion);
        var rightIsNumeric = Version.TryParse(right, out var rightVersion);
        if (leftIsNumeric && rightIsNumeric)
            return leftVersion!.CompareTo(rightVersion);
        if (leftIsNumeric != rightIsNumeric)
            return leftIsNumeric ? 1 : -1;
        return StringComparer.OrdinalIgnoreCase.Compare(left, right);
    }
}
