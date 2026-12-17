using System.Text.Json;
using System.Text.RegularExpressions;
using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Application.Models;
using IncidentIntelligence.Domain.Entities;

namespace IncidentIntelligence.Application.Services;

/// <summary>
/// Transforms source articles into immutable <see cref="InvestigationPlaybookDto"/> snapshots.
/// The async source initializer publishes a complete snapshot before requests are accepted,
/// allowing this singleton to keep its synchronous, in-memory search interface.
/// </summary>
public sealed class InvestigationPlaybookLibrary :
    IInvestigationPlaybookLibrary,
    IInvestigationPlaybookLibraryInitializer
{
    private const int ExpectedArticleCount = 85;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "about", "after", "again", "also", "because", "been", "before", "being", "between", "cannot",
        "could", "does", "during", "from", "have", "into", "issue", "issues", "more", "most", "other",
        "should", "some", "than", "that", "their", "them", "then", "there", "these", "they", "thing",
        "this", "through", "under", "using", "very", "when", "where", "which", "while", "with", "would",
        "unable", "please", "help", "need", "needs", "user", "users", "customer", "customers", "portal",
        "gpv2", "support", "ticket", "tickets", "incident", "incidents", "problem", "error", "issue",
        "the", "and", "for", "not", "but", "are", "was", "were", "his", "her", "its", "our", "you",
        "your", "has", "had", "how", "why", "what", "who", "all", "any", "can", "out", "new", "get"
    };

    private IReadOnlyList<PlaybookEntry> _playbooks = Array.Empty<PlaybookEntry>();

    public IReadOnlyList<InvestigationPlaybookDto> All
        => GetSnapshot().Select(entry => entry.Playbook).ToArray();

    public IReadOnlyList<string> GetSuggestedIssues(int limit = 5)
        => GetSnapshot()
            .Where(entry => entry.IsPublished
                            && entry.ActionableStepCount >= 2
                            && IsCompatibleWithIssue("GPv2", entry.Playbook))
            .GroupBy(entry => SuggestionGroup(entry.Playbook))
            .Select(group => group
                .OrderByDescending(entry => entry.ActionableStepCount)
                .ThenBy(entry => entry.Playbook.Title, StringComparer.OrdinalIgnoreCase)
                .First())
            .OrderBy(entry => SuggestionPriority(entry.Playbook.Title))
            .ThenByDescending(entry => entry.ActionableStepCount)
            .ThenBy(entry => entry.Playbook.Title, StringComparer.OrdinalIgnoreCase)
            .Select(entry => entry.Playbook.Title)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(Math.Max(0, limit))
            .ToArray();

    public IReadOnlyList<InvestigationPlaybookDto> Search(string description, string? moduleName = null, int limit = 5)
    {
        if (string.IsNullOrWhiteSpace(description)) return [];

        var playbooks = GetSnapshot();
        var terms = Tokenize(description);
        var moduleTerms = Tokenize(moduleName);
        if (terms.Count == 0 && moduleTerms.Count == 0) return [];

        var lower = description.ToLowerInvariant();
        var normalizedDescription = NormalizeSearchText(description);
        var exactTitleMatches = playbooks
            .Where(entry => IsCompatibleWithIssue(description, entry.Playbook))
            .Where(entry => string.Equals(NormalizeSearchText(entry.Playbook.Title), normalizedDescription, StringComparison.Ordinal)
                            || Tokenize(entry.Playbook.Title).SetEquals(terms))
            .OrderByDescending(entry => entry.IsPublished)
            .ThenBy(entry => entry.Playbook.Title, StringComparer.OrdinalIgnoreCase)
            .Select(entry => entry.Playbook)
            .Take(1)
            .ToArray();
        if (exactTitleMatches.Length > 0) return exactTitleMatches;

        return playbooks
            .Select(entry => new
            {
                entry.Playbook,
                Score = Score(entry, terms, moduleTerms, lower)
                       + ExactTitleScore(NormalizeSearchText(entry.Playbook.Title), normalizedDescription)
            })
            .Where(candidate => candidate.Score > 0 && IsCompatibleWithIssue(description, candidate.Playbook))
            .OrderByDescending(candidate => candidate.Score)
            .ThenBy(candidate => candidate.Playbook.Title, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .Select(candidate => candidate.Playbook)
            .ToArray();
    }

    private IReadOnlyList<PlaybookEntry> GetSnapshot()
    {
        var playbooks = Volatile.Read(ref _playbooks);
        return playbooks.Count > 0
            ? playbooks
            : throw new InvalidOperationException("The investigation playbook library has not been initialized.");
    }

    public int InitializeFromJson(string? filePath)
    {
        var records = Load(filePath);
        ValidateArticleRecords(records, "JSON");
        return Publish(records);
    }

    public int InitializeFromPostgres(IReadOnlyList<KnowledgeArticle> articles)
    {
        if (articles.Count != ExpectedArticleCount)
        {
            throw new InvalidDataException(
                $"Expected {ExpectedArticleCount} PostgreSQL KB articles, but found {articles.Count}.");
        }

        var records = new ArticleRecord[articles.Count];
        for (var index = 0; index < articles.Count; index++)
        {
            var article = articles[index];
            if (article.SourceOrder != index)
            {
                throw new InvalidDataException(
                    $"PostgreSQL KB SourceOrder is not contiguous at array position {index}.");
            }

            records[index] = new ArticleRecord(
                article.Number,
                article.Version,
                article.ShortDescription,
                article.Author,
                article.Category,
                article.Workflow,
                article.UpdatedRaw,
                article.ArticleBody);
        }

        ValidateArticleRecords(records, "PostgreSQL");
        return Publish(records);
    }

    private int Publish(IReadOnlyList<ArticleRecord> records)
    {
        var playbooks = Build(records);
        if (playbooks.Count == 0)
        {
            throw new InvalidDataException("The selected playbook source contains no usable articles.");
        }

        Volatile.Write(ref _playbooks, playbooks);
        return playbooks.Count;
    }

    private static void ValidateArticleRecords(IReadOnlyList<ArticleRecord> records, string source)
    {
        if (records.Count != ExpectedArticleCount)
        {
            throw new InvalidDataException(
                $"Expected {ExpectedArticleCount} {source} KB articles, but found {records.Count}.");
        }

        var uniquePairs = new HashSet<(string Number, string Version)>();
        foreach (var record in records)
        {
            if (string.IsNullOrWhiteSpace(record.Number)
                || record.Version is null
                || record.ShortDescription is null
                || record.Author is null
                || record.Category is null
                || record.Workflow is null
                || record.Updated is null
                || record.ArticleBody is null)
            {
                throw new InvalidDataException($"{source} KB articles contain a missing required field.");
            }

            if (!uniquePairs.Add((record.Number, record.Version)))
            {
                throw new InvalidDataException(
                    $"{source} KB articles contain a duplicate (number, version) pair.");
            }
        }
    }

    private static bool IsCompatibleWithIssue(string description, InvestigationPlaybookDto playbook)
    {
        var title = playbook.Title;
        var issueIsGpV1 = ContainsAny(description, "gpv1", "gp v1", "global portal v1");
        var articleIsGpV1 = ContainsAny(title, "gpv1", "gp v1", "global portal v1");
        if (articleIsGpV1 != issueIsGpV1 && (articleIsGpV1 || issueIsGpV1)) return false;

        var issueDescribesMissingUser = ContainsAny(description, "user missing", "missing user", "user not found", "user does not exist")
            || (ContainsAny(description, "user") && ContainsAny(description, "missing", "not found", "absent"));
        var playbookDescribesTickets = ContainsAny(title, "ticket", "case", "work order");
        var issueMentionsTickets = ContainsAny(description, "ticket", "case", "work order");
        return !(issueDescribesMissingUser && playbookDescribesTickets && !issueMentionsTickets);
    }

    private static double Score(PlaybookEntry entry, IReadOnlySet<string> terms, IReadOnlySet<string> moduleTerms, string description)
    {
        var title = entry.Playbook.Title.ToLowerInvariant();
        var domain = entry.Playbook.Domain.ToLowerInvariant();
        var search = entry.SearchText;

        double score = 0;
        foreach (var term in terms)
        {
            if (title.Contains(term, StringComparison.Ordinal)) score += 6;
            if (domain.Contains(term, StringComparison.Ordinal)) score += 3;
            score += Math.Min(Occurrences(search, term), 5) * 1.5;
        }

        foreach (var term in moduleTerms)
        {
            if (title.Contains(term, StringComparison.Ordinal)) score += 3;
            if (domain.Contains(term, StringComparison.Ordinal)) score += 1.5;
        }

        if (description.Length > 8 && title.Contains(description, StringComparison.Ordinal)) score += 12;
        return score;
    }

    private static int ExactTitleScore(string title, string description)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(description)) return 0;
        if (string.Equals(title, description, StringComparison.Ordinal)) return 1000;
        return description.Contains(title, StringComparison.Ordinal) ? 250 : 0;
    }

    private static string NormalizeSearchText(string value)
        => Regex.Replace(value.ToLowerInvariant(), @"[^a-z0-9]+", " ").Trim();

    private static IReadOnlyList<PlaybookEntry> Build(IReadOnlyList<ArticleRecord> records)
        => records.Select(ToPlaybook).ToArray();

    private static PlaybookEntry ToPlaybook(ArticleRecord record)
    {
        var title = string.IsNullOrWhiteSpace(record.ShortDescription)
            ? "Unclassified issue pattern"
            : record.ShortDescription.Trim();
        var text = $"{record.ShortDescription}\n{record.ArticleBody}";
        var domain = ClassifyDomain(text);
        var kind = ClassifyKind(text);

        var actionableInstructions = BuildArticleInstructions(title, record.ArticleBody);
        var playbook = new InvestigationPlaybookDto(
            string.IsNullOrWhiteSpace(record.Version) ? record.Number : $"{record.Number}-{record.Version}",
            title,
            kind,
            domain,
            MapEscalationTeam(record.Category, domain),
            BuildInvestigationFlow(title, actionableInstructions),
            BuildCommonOutcomes(text),
            BuildTechnicalValidation(text));

        var searchText = string.Join(' ', new[]
        {
            record.ShortDescription, record.Category, record.ArticleBody, domain, kind
        }).ToLowerInvariant();

        return new PlaybookEntry(
            playbook,
            searchText,
            string.Equals(record.Workflow, "Published", StringComparison.OrdinalIgnoreCase),
            actionableInstructions.Length);
    }

    private static string[] ExtractActionableInstructions(string articleBody)
    {
        var numberedSteps = ExtractNumberedInstructions(articleBody);
        if (numberedSteps.Length >= 2) return numberedSteps;

        return Regex.Split(articleBody, @"(?<=[.!?;])\s+|\r?\n+")
            .Select(segment => Regex.Replace(segment, @"^\s*(?:\d+(?:\.\d+)*[.)]?|[-*•])\s*", string.Empty).Trim())
            .Where(segment => segment.Length >= 24)
            .Where(segment => Regex.IsMatch(segment,
                @"\b(check\w*|verif\w*|validat\w*|confirm\w*|review\w*|compar\w*|identif\w*|ensur\w*|inspect\w*|search\w*|open\w*|navigat\w*|select\w*|click\w*|filter\w*|run|quer\w*|retriev\w*|record\w*|captur\w*|escalat\w*|rais\w*|submit\w*|appl\w*|determin\w*|trace\w*|retest\w*|reproduc\w*|troubleshoot\w*|download\w*|view\w*|use|follow\w*|provid\w*|includ\w*|enter\w*|access\w*|creat\w*|execut\w*|test\w*|assess\w*|monitor\w*|configur\w*|restart\w*)\b",
                RegexOptions.IgnoreCase))
            .Where(segment => Regex.IsMatch(segment,
                @"^\s*(?:(?:step\s+\d+[:.)–-]?|L[12]\s*[:–-]?|\d+[.)]|[-*])\s*)?(?:check\w*|verif\w*|validat\w*|confirm\w*|review\w*|compar\w*|identif\w*|ensur\w*|inspect\w*|search\w*|open\w*|navigat\w*|select\w*|click\w*|filter\w*|run|quer\w*|retriev\w*|record\w*|captur\w*|escalat\w*|rais\w*|submit\w*|appl\w*|determin\w*|trace\w*|retest\w*|reproduc\w*|troubleshoot\w*|download\w*|view\w*|use|follow\w*|provid\w*|includ\w*|enter\w*|access\w*|creat\w*|execut\w*|test\w*|assess\w*|monitor\w*|configur\w*|restart\w*|attempt\w*|perform\w*|analyz\w*)\b",
                RegexOptions.IgnoreCase))
            .Where(segment => !Regex.IsMatch(segment,
                @"^(this article|this document|the purpose|the objective|this section|the following article)\b",
                RegexOptions.IgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static string[] ExtractNumberedInstructions(string articleBody)
    {
        var headers = Regex.Matches(articleBody, @"\bL([12])\s+(?:TRIAGE|INVESTIGATION)\s+STEPS\b", RegexOptions.IgnoreCase)
            .Cast<Match>()
            .ToArray();
        var result = new List<string>();

        if (headers.Length == 0)
            result.AddRange(ExtractNumberedSection(articleBody, string.Empty));
        else
        {
            for (var i = 0; i < headers.Length; i++)
            {
                var header = headers[i];
                var end = i + 1 < headers.Length ? headers[i + 1].Index : articleBody.Length;
                result.AddRange(ExtractNumberedSection(
                    articleBody[(header.Index + header.Length)..end], $"L{header.Groups[1].Value}"));
            }
        }

        return result.ToArray();
    }

    private static IReadOnlyList<string> ExtractNumberedSection(string section, string level)
    {
        var expected = Regex.Match(section,
            @"\bL[12]\s+Expected\s+Outcome\b([\s\S]*?)(?=\bReference\b|$)", RegexOptions.IgnoreCase);
        var stepText = expected.Success ? section[..expected.Index] : section;
        var markers = Regex.Matches(stepText, @"\bStep\s*\d{1,2}\s*[:.)–-]\s*", RegexOptions.IgnoreCase)
            .Cast<Match>()
            .ToArray();
        if (markers.Length < 2) return [];

        var result = new List<string>();
        for (var i = 0; i < markers.Length; i++)
        {
            var marker = markers[i];
            var end = i + 1 < markers.Length ? markers[i + 1].Index : stepText.Length;
            var body = NormalizeArticleText(stepText[(marker.Index + marker.Length)..end]);
            if (body.Length < 12) continue;

            var title = NumberedStepTitle(body);
            var titleLine = string.IsNullOrWhiteSpace(level) ? title : $"{level} · {title}";
            var detail = body.StartsWith(title, StringComparison.OrdinalIgnoreCase)
                ? body[title.Length..].TrimStart(' ', ':', '-', '–')
                : body;
            var instruction = string.IsNullOrWhiteSpace(level) ? detail : $"{level} — {detail}";
            result.Add($"{titleLine}\n{instruction}");
        }

        if (result.Count > 0 && expected.Success)
        {
            var outcome = NormalizeArticleText(expected.Groups[1].Value);
            if (outcome.Length > 0) result[^1] += $"\nExpected outcome: {outcome}";
        }

        return result;
    }

    private static string NumberedStepTitle(string text)
    {
        const string actions = @"check\w*|verif\w*|validat\w*|confirm\w*|review\w*|compar\w*|identif\w*|ensur\w*|inspect\w*|search\w*|open\w*|navigat\w*|select\w*|click\w*|filter\w*|run|quer\w*|retriev\w*|record\w*|captur\w*|escalat\w*|rais\w*|submit\w*|appl\w*|determin\w*|trace\w*|retest\w*|reproduc\w*|troubleshoot\w*|download\w*|view\w*|use|follow\w*|provid\w*|includ\w*|enter\w*|access\w*|creat\w*|execut\w*|test\w*|assess\w*|monitor\w*|configur\w*|restart\w*|attempt\w*|perform\w*|analyz\w*";
        var matches = Regex.Matches(text, @"\b(?:" + actions + @")\b", RegexOptions.IgnoreCase)
            .Cast<Match>()
            .ToArray();
        if (matches.Length > 1 && matches[0].Index <= 12 && matches[1].Index - matches[0].Index >= 8)
            return CleanStepTitle(text[..matches[1].Index]);

        var structuralLabel = Regex.Match(text, @"\s+(?:Review|Possible actions|If unresolved|Check for|Confirm|Observe):", RegexOptions.IgnoreCase);
        if (structuralLabel.Success && structuralLabel.Index is >= 8 and <= 80)
            return CleanStepTitle(text[..structuralLabel.Index]);

        var firstAction = matches.FirstOrDefault();
        if (firstAction is not null && firstAction.Index >= 8 && firstAction.Index <= 80)
        {
            var heading = text[..firstAction.Index].Trim().TrimEnd(':', '.', ';');
            if (heading.Length > 0) return CleanStepTitle(heading);
        }

        return CleanStepTitle(string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(6)));
    }

    private static string CleanStepTitle(string title)
        => Regex.Replace(title, @"\s+(?:Review|Possible actions|If unresolved|Check for|Confirm|Observe):.*$", string.Empty, RegexOptions.IgnoreCase)
            .Trim()
            .TrimEnd(':', '.', ';');

    private static string NormalizeArticleText(string text)
        => Regex.Replace(text, @"\s+", " ").Trim();

    private static string[] BuildArticleInstructions(string title, string articleBody)
    {
        if (ContainsAny(title, "Facility Access Tickets Not Visible on the Client Portal or Returned by the API"))
        {
            return
            [
                "Confirm the Facility Access request was successfully created through GPv2 or the Facility Access API. Record the generated CS (Case) and WO (Work Order) numbers. If the request was not created, investigate request creation failure separately.",
                "Search Cosmos DB using the customer's CS or WO number and confirm that the ticket exists in the GPv2 backend.",
                "Verify that the same ticket exists in GSN. If it exists in both Cosmos DB and GSN, the backend record was created successfully; continue with API retrieval validation.",
                "Obtain the customer's API endpoint or URL, headers, request body, and relevant ticket information. Check whether the customer is using the legacy facilityaccess-v1 / Access Ticket / getTicketDetails endpoint identified in this KB as GPv1.",
                "Verify that the retrieval API is supported for GPv2-created tickets. The legacy GPv1 endpoint may not return GPv2-created records. If the integration uses GPv1, guide the customer to migrate to the supported GPv2/GSN API; consult the L3 Dev/Product team if the correct endpoint or migration path is unclear."
            ];
        }

        if (ContainsAny(title, "planned maintenance") && ContainsAny(title, "filter criteria"))
        {
            return
            [
                "Compare the work order type with the GPv2 API filter: Planned Maintenance or Emergency.",
                "Confirm Customer Notification Required is Yes; records without customer notification are excluded from the standard API results.",
                "Check the work order Updated Date. The standard API includes records updated after July 1, 2025.",
                "Check the work order state. The standard API includes Ready, WIP, Closed, and Cancelled.",
                "If the record fails any standard filter, raise a Non-Standard Request through Employee Center. Include the work order ID if known, approximate creation date, and a brief issue summary."
            ];
        }

        if (ContainsAny(title, "unable to login", "cannot login", "unable to log in", "cannot log in")
            && ContainsAny(articleBody, "SSL inspection")
            && ContainsAny(articleBody, "MFA", "mobile phone"))
        {
            return
            [
                WorkflowStep("Confirm Login Scope", "L1 — Identify the affected user or users, account/site, and time of failure. Confirm whether the user is stuck on the loading spinner or MFA. Record the exact error and, if present, the HTTP status and authentication endpoint that returned it."),
                WorkflowStep("Check Browser Troubleshooting", "L1 — Check whether the user cleared browser cache and cookies, closed and reopened the browser, opened GPv2 in an Incognito/InPrivate session, and retried login. Record which actions were already completed and their results; do not repeat completed steps without a reason."),
                WorkflowStep("Verify MFA Mobile Number", "L1 — Have the authorized User Management or Identity owner confirm that the affected user's registered mobile number is accurate and current. Correct an outdated number through the approved identity-management process, then ask the user to retry login."),
                WorkflowStep("Investigate HTTP 400 Responses", "L2 — If access-code, password, or email validation requests return HTTP 400, work with the customer's IT team to determine whether outbound HTTPS traffic to GPv2 authentication services is being intercepted or modified by SSL inspection or web filtering. The KB identifies this as a cause of failed authentication requests."),
                WorkflowStep("Exclude GPv2 URLs from SSL Inspection", "L2 — Ask the customer's IT team to exclude each of these documented base URLs from SSL inspection and web filtering: https://asc-prd-gapi-gateway-service.prd-api.digitalrealty.com\nhttps://api.interxion.com\nhttps://login.digitalrealty.com\nhttps://dc.services.visualstudio.com\nhttps://globalportal.digitalrealty.com\nhttps://gpx.digitalrealty.com"),
                WorkflowStep("Retest GPv2 Login", "L1/L2 — After the mobile number is confirmed or the URL exclusions are applied, open a new Incognito/InPrivate session, attempt GPv2 login, complete MFA, and confirm the portal loads successfully. Record which change restored access."),
                WorkflowStep("Escalate to Technical Application Team", "L2 — If the issue remains, include the affected scope, timestamp, exact error and HTTP response, failing authentication endpoint, browser-test results, MFA mobile-number verification result, and the customer's SSL-inspection and URL-exclusion status.")
            ];
        }

        static string WorkflowStep(string title, string instruction) => $"{title}\n{instruction}";

        return ExtractActionableInstructions(articleBody);
    }

    private static IReadOnlyList<string> BuildInvestigationFlow(string title, IReadOnlyList<string> actionableInstructions)
        => [$"Confirm the reported behavior matches this documented issue: {title}. Record the affected user, account or site, time, expected result, and observed result.", ..actionableInstructions];

    private static int SuggestionPriority(string title)
    {
        if (ContainsAny(title, "unable to login", "login issue")) return 0;
        if (ContainsAny(title, "service ticket", "ticket visibility")) return 1;
        if (ContainsAny(title, "remote hands")) return 2;
        if (ContainsAny(title, "cross connect")) return 3;
        if (ContainsAny(title, "facility access")) return 4;
        return 5;
    }

    private static string SuggestionGroup(InvestigationPlaybookDto playbook)
    {
        var title = playbook.Title;
        if (ContainsAny(title, "login", "authentication")) return "login";
        if (ContainsAny(title, "remote hands")) return "remote hands";
        if (ContainsAny(title, "cross connect")) return "cross connect";
        if (ContainsAny(title, "facility access")) return "facility access";
        if (ContainsAny(title, "service ticket", "ticket", "case")) return "service tickets";
        return playbook.Domain;
    }

    private static IReadOnlyList<string> BuildCommonOutcomes(string text)
    {
        var outcomes = new List<string>();
        AddIf(outcomes, text, ["resolv", "resolution", "fixed", "restore", "recover"],
            "Issue resolved and confirmed with the requesting user");
        AddIf(outcomes, text, ["synchroni", "export", "re-trigger", "retrigger", "reflect"],
            "Source and destination systems are synchronized");
        AddIf(outcomes, text, ["permission", "role", "privilege", "authoriz"],
            "Access and permissions match expectations");
        AddIf(outcomes, text, ["escalat", "l3"],
            "Escalated to the owning team with supporting evidence");
        AddIf(outcomes, text, ["ticket", "case", "work order"],
            "Ticket and case state is consistent across systems");
        AddIf(outcomes, text, ["monitor", "alert", "dashboard"],
            "Monitoring signals return to normal");

        if (outcomes.Count == 0)
            outcomes.Add("Expected state confirmed and the issue is closed");

        return outcomes.Distinct(StringComparer.OrdinalIgnoreCase).Take(4).ToArray();
    }

    private static IReadOnlyList<string> BuildTechnicalValidation(string text)
    {
        if (ContainsAny(text, "unable to login", "cannot login", "unable to log in", "cannot log in")
            && ContainsAny(text, "SSL inspection")
            && ContainsAny(text, "MFA", "mobile phone"))
        {
            return
            [
                "SSL inspection is performed by firewalls or proxy devices that decrypt, inspect, and re-encrypt HTTPS traffic. If authentication traffic is inspected or modified, GPv2 login validation requests may fail with HTTP 400 responses.",
                "The source KB references an Identity Service database screenshot and a GUM database account-selection note, but it does not provide a complete query or database-change procedure. Use the approved identity-management process and involve the owning team for any database-level validation or correction."
            ];
        }

        // Keep the technical instructions authored in this KB. Synthesizing a
        // generic check from a keyword (for example, any mention of "API") made
        // unrelated articles display identical technical guidance.
        var technicalTerms = new[]
        {
            "api", "endpoint", "http", "oauth", "token", "sql", "database", "query",
            "stored procedure", "service bus", "topic", "application insights", "log",
            "json", "payload", "function", "cosmos", "http", "cpu", "memory", "latency"
        };

        return Regex.Split(text, @"(?<=[.!?;])\s+|\r?\n+")
            .Select(segment => segment.Trim())
            .Where(segment => segment.Length >= 24
                              && technicalTerms.Any(term => segment.Contains(term, StringComparison.OrdinalIgnoreCase))
                              && !Regex.IsMatch(segment, @"^(this article|this document|the purpose)\b", RegexOptions.IgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static string ClassifyKind(string text)
    {
        var lower = text.ToLowerInvariant();
        if (ContainsAny(lower, "runbook", "monitor", "maintenance", "scheduled", "data flow", "lineage",
                "pipeline", "architecture", "reference", "process", "onboarding", "mapping"))
            return "Operational";
        if (ContainsAny(lower, "resolv", "resolution", "workaround", "remediat", "restore", "recover", "fix"))
            return "Resolution";
        return "Investigation";
    }

    private static string ClassifyDomain(string text)
    {
        var lower = text.ToLowerInvariant();
        if (ContainsAny(lower, "migrat", "cutover", "onboard", "import", "wave"))
            return "Account Migration & Onboarding";
        if (ContainsAny(lower, "permission", "role", "privilege", "entitle", "authoriz", "gum"))
            return "Roles & Permissions";
        if (ContainsAny(lower, "login", "log in", "authentication", "sso", "oauth", "password"))
            return "Login & Authentication";
        if (ContainsAny(lower, "cross connect", "cross-connect", "inventory", "space", "rack", "port", "carma", "itracs"))
            return "Sites, Locations & Inventory";
        if (ContainsAny(lower, "facility", "badge", "visitor", "loading dock"))
            return "Facility Access";
        if (ContainsAny(lower, "site", "location", "address", "demarcation"))
            return "Sites & Locations";
        if (ContainsAny(lower, "notification", "report", "dashboard"))
            return "Notifications & Reporting";
        if (ContainsAny(lower, "database", "sql", "cpu", "performance", "latency", "timeout", "service bus", "synapse", "api"))
            return "Database & Integration";
        if (ContainsAny(lower, "ticket", "case", "work order", "request", "approval"))
            return "Service Tickets & Cases";
        if (ContainsAny(lower, "account", "user", "profile", "contact"))
            return "User & Account Management";
        return "General Support";
    }

    private static string MapEscalationTeam(string category, string domain)
    {
        var lower = (category ?? string.Empty).Trim().ToLowerInvariant();
        if (lower.Contains("database")) return "Database Team";
        if (lower.Contains("technical app")) return "Technical Application Team";
        if (lower.Contains("service ticket")) return "Service Ticket Flow Team";
        if (lower.Contains("application flow")) return "Application Flow Team";
        if (lower.Contains("global portal")) return "Global Portal Support Team";
        if (lower.Contains("portal")) return "Portal Support Team";
        if (lower.Contains("l3")) return "L3 Engineering";

        return domain switch
        {
            "Database & Integration" => "Database & Integration Team",
            "Roles & Permissions" => "User Management Team",
            "Login & Authentication" => "Identity & Access Team",
            "Account Migration & Onboarding" => "Migration & Onboarding Team",
            "Sites, Locations & Inventory" => "Inventory & DCIM Team",
            "Facility Access" => "Facility Access Team",
            "Sites & Locations" => "Site Operations Team",
            "Notifications & Reporting" => "Reporting Team",
            "Service Tickets & Cases" => "Service Desk",
            _ => "L2 Support"
        };
    }

    private static void AddIf(List<string> target, string text, string[] signals, string value)
    {
        if (target.Contains(value, StringComparer.OrdinalIgnoreCase)) return;
        if (ContainsAny(text.ToLowerInvariant(), signals)) target.Add(value);
    }

    private static bool ContainsAny(string text, params string[] terms)
        => terms.Any(term => text.Contains(term, StringComparison.OrdinalIgnoreCase));

    private static int Occurrences(string haystack, string needle)
    {
        if (needle.Length == 0) return 0;
        var count = 0;
        var index = haystack.IndexOf(needle, StringComparison.Ordinal);
        while (index >= 0 && count < 6)
        {
            count++;
            index = haystack.IndexOf(needle, index + needle.Length, StringComparison.Ordinal);
        }
        return count;
    }

    private static HashSet<string> Tokenize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];
        return Regex.Matches(text.ToLowerInvariant(), "[a-z0-9]{3,}")
            .Cast<Match>()
            .Select(match => match.Value)
            .Where(term => !StopWords.Contains(term))
            .ToHashSet(StringComparer.Ordinal);
    }

    private static IReadOnlyList<ArticleRecord> Load(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new InvalidOperationException("Data:PlaybookSourceFilePath is not configured for the JSON source.");
        }

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("The configured JSON playbook source file does not exist.", filePath);
        }

        using var stream = File.OpenRead(filePath);
        var records = JsonSerializer.Deserialize<List<ArticleRecord?>>(stream, JsonOptions)
            ?? throw new InvalidDataException("The JSON playbook source must contain an array of articles.");
        if (records.Any(record => record is null))
        {
            throw new InvalidDataException("The JSON playbook source contains a null article.");
        }

        return records.Select(record => record!).ToArray();
    }

    private sealed record PlaybookEntry(
        InvestigationPlaybookDto Playbook,
        string SearchText,
        bool IsPublished,
        int ActionableStepCount);

    private sealed record ArticleRecord(
        string Number,
        string Version,
        string ShortDescription,
        string Author,
        string Category,
        string Workflow,
        string Updated,
        string ArticleBody);
}
