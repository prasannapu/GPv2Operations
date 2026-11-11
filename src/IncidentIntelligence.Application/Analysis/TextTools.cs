using System.Text;
using System.Text.RegularExpressions;

namespace IncidentIntelligence.Application.Analysis;

/// <summary>
/// Shared text normalisation helpers used by every stage of the analysis pipeline.
/// Everything here is deterministic: the same workbook always yields the same insights.
/// </summary>
internal static partial class TextTools
{
    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "the","a","an","and","or","to","of","for","in","on","at","is","was","were","be","been","being",
        "with","this","that","it","as","by","from","has","have","had","we","i","you","they","he","she",
        "not","no","do","does","did","done","all","any","can","will","just","than","then","there","their",
        "them","also","please","kind","regards","thanks","hi","hello","dear","following","up","update",
        "updates","updated","using","used","use","able","unable","get","got","am","are","due","after",
        "before","over","under","again","further","once","here","when","where","how","all","both","each",
        "few","more","most","other","some","such","only","own","same","so","very","now","per","via","etc",
        "issue","issues","ticket","tickets","incident","problem","resolution","category","subcategory",
        "customer","support","team","gpv2","portal","global","would","could","shall","should","may",
        "within","next","seven","days","happy","help","assistance","reopened","reopen","good","best",
        // Generic conversational / process filler that otherwise becomes a meaningless
        // "workflow" label (e.g. "First Follow", "Let Know", "Steps Taken").
        "first","follow","followup","following","further","steps","step","taken","take","confirm",
        "confirmed","confirmation","whether","additional","info","information","currently","current",
        "reach","reachout","thank","thanks","need","needed","needing","share","shared","sharing",
        "initial","initially","review","reviewed","reviewing","assist","assistance","await","awaiting",
        "waiting","wait","contact","contacted","contacting","inform","informed","informing","check",
        "checked","checking","verify","verified","verification","investigate","investigated",
        "investigating","investigation","our","let","know","knowing","known","regarding","basic",
        "simple","normal","standard","general","quick","brief","short","note","notes","comment",
        "comments","action","approach","provide","provided","providing","send","sent","sending",
        "attach","attached","attaching","mention","mentioned","state","stated","kindly","hour",
        "hours","day","days","week","weeks","month","months","today","tomorrow","yesterday","okay",
        "sure","yes","forward","back","kindly","prompt","promptly","mentioned","concerned","required",
        "require","requires","requiring"
    };

    [GeneratedRegex(@"\d{1,2}/[A-Za-z]{3}/\d{4}\s+\d{1,2}:\d{2}(:\d{2})?\s+-\s+[^(\r\n]*(\([^)]*\))?")]
    private static partial Regex WorkNoteHeader();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex HtmlTag();

    [GeneratedRegex(@"https?://\S+")]
    private static partial Regex Url();

    [GeneratedRegex(@"[^\p{L}\p{Nd}]+")]
    private static partial Regex NonWord();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    /// <summary>Strips ServiceNow note headers, HTML, URLs and collapses whitespace.</summary>
    public static string Clean(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var text = raw
            .Replace("&nbsp;", " ", StringComparison.OrdinalIgnoreCase)
            .Replace("&amp;", "&", StringComparison.OrdinalIgnoreCase)
            .Replace("&#39;", "'", StringComparison.OrdinalIgnoreCase)
            .Replace("&quot;", "\"", StringComparison.OrdinalIgnoreCase)
            .Replace('\r', '\n');
        text = WorkNoteHeader().Replace(text, " ");
        text = HtmlTag().Replace(text, " ");
        text = Url().Replace(text, " ");
        return Whitespace().Replace(text, " ").Trim();
    }

    /// <summary>Splits cleaned text into sentences on line breaks and sentence punctuation.</summary>
    public static List<string> Sentences(string? raw)
    {
        var cleaned = Clean(raw);
        if (cleaned.Length == 0) return new List<string>();

        var parts = new List<string>();
        foreach (var line in cleaned.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var sentence in Regex.Split(line, @"(?<=[.!?])\s+"))
            {
                var value = sentence.Trim();
                if (value.Length > 3) parts.Add(value);
            }
        }
        return parts;
    }

    /// <summary>Lower-cased alphanumeric token stream with stop words and 2 char tokens removed.</summary>
    public static List<string> Tokens(string? raw)
    {
        var tokens = new List<string>();
        var normalized = NonWord().Replace(Clean(raw).ToLowerInvariant(), " ");
        foreach (var token in normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (token.Length < 3 || StopWords.Contains(token) || token.All(char.IsDigit)) continue;
            tokens.Add(token);
        }
        return tokens;
    }

    public static string NormalizeSentence(string sentence)
    {
        var value = NonWord().Replace(sentence.ToLowerInvariant(), " ");
        return Whitespace().Replace(value, " ").Trim();
    }

    /// <summary>Keyword match: substrings for stems of 5+ chars, whole words otherwise.</summary>
    public static bool ContainsKeyword(string normalizedText, string keyword)
    {
        if (string.IsNullOrEmpty(normalizedText) || string.IsNullOrEmpty(keyword)) return false;
        return keyword.Length >= 5
            ? normalizedText.Contains(keyword, StringComparison.Ordinal)
            : Regex.IsMatch(normalizedText, $@"\b{Regex.Escape(keyword)}\b");
    }

    public static string ToTitleCase(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return value;
        var sb = new StringBuilder(value.Length);
        var startOfWord = true;
        foreach (var c in value)
        {
            if (char.IsLetter(c))
            {
                sb.Append(startOfWord && char.IsLower(c) ? char.ToUpperInvariant(c) : c);
                startOfWord = false;
            }
            else
            {
                sb.Append(c);
                startOfWord = true;
            }
        }
        return sb.ToString();
    }

    public static string Truncate(string value, int max)
        => string.IsNullOrEmpty(value) || value.Length <= max ? value : value[..max].TrimEnd() + "...";
}
