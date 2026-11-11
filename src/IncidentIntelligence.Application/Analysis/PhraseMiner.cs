using System.Text;

namespace IncidentIntelligence.Application.Analysis;

/// <summary>A recurring phrase detected across the incident history.</summary>
public sealed class MinedPhrase
{
    public required string Text { get; init; }
    public required int DocumentFrequency { get; init; }
    public HashSet<int> Documents { get; } = new();
}

/// <summary>Outcome of one phrase-mining pass, including the diagnostics shown in the AI pipeline view.</summary>
public sealed class MiningResult
{
    public List<MinedPhrase> Phrases { get; init; } = new();
    public int BoilerplateSentences { get; init; }
    public int RecurringPhraseCandidates { get; init; }
    public int TokensAnalyzed { get; init; }
}

/// <summary>
/// Detects the repetitive workflows hidden in work notes, resolution notes and closures.
/// The method is intentionally transparent: strip repeated boilerplate sentences, mine
/// action-bearing n-grams, keep phrases that recur often enough to be operational patterns,
/// then collapse overlapping phrases so the same workflow is not reported twice.
/// </summary>
internal static class PhraseMiner
{
    /// <summary>Cues that mark a n-gram as a workflow/action phrase rather than narrative text.</summary>
    private static readonly string[] ActionCues =
    {
        "verif", "check", "valid", "confirm", "review", "analy", "investig", "escal", "assign",
        "resolv", "fix", "deploy", "updat", "config", "enabl", "disabl", "grant", "provision",
        "reset", "restore", "submit", "creat", "delet", "add", "edit", "migrat", "sync", "rerun",
        "replay", "follow", "triag", "inform", "shar", "contact", "await", "wait", "reproduc",
        "render", "fail", "error", "timeout", "wrong", "dupl", "expire", "lock", "request",
        "access", "approv", "alert", "notification", "badge", "permission", "role", "mfa",
        "login", "password", "passcode", "search", "quer", "download", "upload", "import", "export"
    };

    private const int MaxPhrases = 40;

    /// <summary>Sentences repeated across the corpus (sign-offs, disclaimers, auto-replies) that carry no signal.</summary>
    public static HashSet<string> FindBoilerplate(IReadOnlyList<List<string>> sentencesPerDoc, int total)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var sentences in sentencesPerDoc)
        {
            foreach (var distinct in sentences.Select(TextTools.NormalizeSentence).Distinct(StringComparer.Ordinal))
            {
                if (distinct.Length == 0) continue;
                counts[distinct] = counts.GetValueOrDefault(distinct) + 1;
            }
        }

        var threshold = Math.Max(4, (int)Math.Ceiling(total * 0.06));
        return counts
            .Where(kv => kv.Value >= threshold && kv.Key.Split(' ').Length >= 6)
            .Select(kv => kv.Key)
            .ToHashSet(StringComparer.Ordinal);
    }

    public static MiningResult Mine(IReadOnlyList<string> documents, int minDocuments)
    {
        var sentencesPerDoc = documents.Select(TextTools.Sentences).ToList();
        var boilerplate = FindBoilerplate(sentencesPerDoc, documents.Count);

        var tokensPerDoc = new List<string>[documents.Count];
        var docGrams = new HashSet<string>[documents.Count];
        var frequency = new Dictionary<string, int>(StringComparer.Ordinal);
        var tokensAnalyzed = 0;

        for (var d = 0; d < documents.Count; d++)
        {
            var kept = sentencesPerDoc[d]
                .Where(s => !boilerplate.Contains(TextTools.NormalizeSentence(s)))
                .ToList();

            var tokens = TextTools.Tokens(string.Join(' ', kept));
            tokensPerDoc[d] = tokens;
            tokensAnalyzed += tokens.Count;

            var grams = BuildActionGrams(tokens);
            docGrams[d] = grams;
            foreach (var gram in grams)
                frequency[gram] = frequency.GetValueOrDefault(gram) + 1;
        }

        var maxDocuments = (int)Math.Floor(documents.Count * 0.3);
        var candidates = frequency
            .Where(kv => kv.Value >= minDocuments && kv.Value <= maxDocuments)
            .Select(kv => kv.Key)
            .ToList();

        // Keep only the surviving candidates in memory so co-occurrence stays cheap.
        var candidateSet = candidates.ToHashSet(StringComparer.Ordinal);
        var documentSets = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);
        for (var d = 0; d < documents.Count; d++)
        {
            foreach (var gram in docGrams[d])
            {
                if (!candidateSet.Contains(gram)) continue;
                if (!documentSets.TryGetValue(gram, out var set))
                {
                    set = new HashSet<int>();
                    documentSets[gram] = set;
                }
                set.Add(d);
            }
        }

        var ranked = candidates
            .OrderByDescending(c => frequency[c])
            .ThenByDescending(c => c.Length)
            .ToList();

        var accepted = new List<MinedPhrase>();
        foreach (var candidate in ranked)
        {
            if (accepted.Count >= MaxPhrases) break;
            var docs = documentSets[candidate];
            var redundant = accepted.Any(existing =>
            {
                var other = documentSets[existing.Text];
                var overlap = docs.Intersect(other).Count();
                return overlap >= 0.55 * Math.Min(docs.Count, other.Count);
            });
            if (redundant) continue;

            accepted.Add(new MinedPhrase { Text = candidate, DocumentFrequency = frequency[candidate] });
        }

        foreach (var phrase in accepted)
            phrase.Documents.UnionWith(documentSets[phrase.Text]);

        return new MiningResult
        {
            Phrases = accepted.OrderByDescending(p => p.DocumentFrequency).ToList(),
            BoilerplateSentences = boilerplate.Count,
            RecurringPhraseCandidates = frequency.Count(kv => kv.Value >= minDocuments),
            TokensAnalyzed = tokensAnalyzed
        };
    }

    /// <summary>Best matching phrase for a document, preferring longer and more frequent phrases.</summary>
    public static MinedPhrase? BestMatch(IReadOnlyList<MinedPhrase> phrases, int documentIndex)
    {
        MinedPhrase? best = null;
        var bestScore = 0.0;
        foreach (var phrase in phrases)
        {
            if (!phrase.Documents.Contains(documentIndex)) continue;
            var score = phrase.Text.Split(' ').Length * Math.Sqrt(phrase.DocumentFrequency);
            if (score > bestScore)
            {
                bestScore = score;
                best = phrase;
            }
        }
        return best;
    }

    /// <summary>Phrases that recur inside a subset of incidents - used as evidence of manual steps.</summary>
    public static IReadOnlyList<string> CommonPhrases(IReadOnlyList<string> documents, IEnumerable<int> members, int minCount, int max)
    {
        var memberSet = members.ToHashSet();
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var index in memberSet)
        {
            if (index < 0 || index >= documents.Count) continue;
            var sentences = TextTools.Sentences(documents[index]);
            var tokens = TextTools.Tokens(string.Join(' ', sentences));
            foreach (var gram in BuildActionGrams(tokens))
                counts[gram] = counts.GetValueOrDefault(gram) + 1;
        }

        return counts
            .Where(kv => kv.Value >= minCount)
            .OrderByDescending(kv => kv.Value)
            .ThenByDescending(kv => kv.Key.Length)
            .Take(max)
            .Select(kv => TextTools.ToTitleCase(kv.Key))
            .ToList();
    }

    private static HashSet<string> BuildActionGrams(IReadOnlyList<string> tokens)
    {
        var grams = new HashSet<string>(StringComparer.Ordinal);
        if (tokens.Count < 2) return grams;

        for (var i = 0; i < tokens.Count; i++)
        {
            if (!HasCue(tokens, i)) continue;

            // Anchor every n-gram window on an action cue so narrative filler never becomes a pattern.
            for (var start = Math.Max(0, i - 2); start <= i; start++)
            {
                for (var length = 2; length <= 4; length++)
                {
                    var end = start + length - 1;
                    if (end >= tokens.Count || end - i > 1) continue;
                    if (start > i) continue;
                    grams.Add(string.Join(' ', tokens.Skip(start).Take(length)));
                }
            }
        }

        return grams;
    }

    private static bool HasCue(IReadOnlyList<string> tokens, int index)
    {
        var token = tokens[index];
        foreach (var cue in ActionCues)
        {
            if (token.StartsWith(cue, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    public static string Describe(IReadOnlyList<string> tokens)
    {
        var sb = new StringBuilder();
        foreach (var token in tokens) sb.Append(token).Append(' ');
        return sb.ToString().Trim();
    }
}
