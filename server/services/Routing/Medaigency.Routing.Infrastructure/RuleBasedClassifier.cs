using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Medaigency.Routing.Application;
using Medaigency.Routing.Domain;

namespace Medaigency.Routing.Infrastructure;

/// <summary>
/// Simulated AI classifier: keyword rules in Arabic and English from classification-rules.json.
/// It shows its evidence (matched terms) and asks for review when unsure, like the real model must (FR-AI-01).
/// </summary>
internal sealed partial class RuleBasedClassifier : IIncidentClassifier
{
    private const double ReviewBelow = 0.6;
    private static readonly string[] ArabicPrefixes = ["", "ال", "و", "وال", "ب", "بال", "ل", "لل", "ف", "فال"];
    private readonly Rules _rules;
    private readonly (RuleType Type, (string Original, string Normalized)[] Keywords)[] _types;
    private readonly (string Original, string Normalized)[] _boosters;
    private readonly Regex _casualties;

    public RuleBasedClassifier(string rulesFile)
    {
        _rules = JsonSerializer.Deserialize<Rules>(File.ReadAllText(rulesFile), new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } })
            ?? throw new InvalidOperationException("The classification rules file is empty.");

        // Normalise every term once, at startup; classification then only normalises the report.
        _types = [.. _rules.Types.Select(t => (t, t.Keywords.Select(k => (k, Normalize(k))).ToArray()))];
        _boosters = [.. _rules.SeverityBoosters.Select(b => (b, Normalize(b)))];
        var words = string.Join('|', _rules.CasualtyWords.Select(w => Regex.Escape(Normalize(w))));
        _casualties = new Regex($@"([0-9]{{1,4}}) ({words})", RegexOptions.Compiled, TimeSpan.FromMilliseconds(100));
    }

    public Classification Classify(string text)
    {
        var normalized = Normalize(text);
        var tokens = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var hits = _types
            .SelectMany(t => t.Keywords.Where(k => Contains(normalized, tokens, k.Normalized)).Select(k => (t.Type, k.Original, k.Normalized)))
            .ToArray();

        // A term inside a longer term of another type counts only for the longer one: "إطلاق نار" is shooting, not fire.
        var matches = hits
            .Where(h => !hits.Any(o => o.Type != h.Type && o.Normalized.Length > h.Normalized.Length && o.Normalized.Contains(h.Normalized, StringComparison.Ordinal)))
            .GroupBy(h => h.Type)
            .Select(g => (Type: g.Key, Terms: g.Select(h => h.Original).ToArray()))
            .OrderByDescending(m => m.Terms.Length)
            .ThenByDescending(m => m.Type.Severity)
            .ToArray();

        if (matches.Length == 0)
        {
            return new Classification("unknown", Severity.Medium, [], 0, [], NeedsReview: true, _rules.Model);
        }

        var primary = matches[0];
        var severity = matches.Max(m => m.Type.Severity);
        var boosters = _boosters.Where(b => Contains(normalized, tokens, b.Normalized)).Select(b => b.Original).ToArray();
        var casualties = CountCasualties(normalized);
        if (boosters.Length > 0 || casualties >= _rules.MassCasualtyThreshold)
        {
            severity = (Severity)Math.Min((int)Severity.Critical, (int)severity + 1);
        }

        List<string> capabilities = [.. matches.SelectMany(m => m.Type.Capabilities).Distinct()];
        if (casualties >= _rules.MassCasualtyThreshold && !capabilities.Contains("HospitalBeds"))
        {
            capabilities.Add("HospitalBeds");
        }

        var confidence = Math.Round(Math.Min(0.95, 0.45 + (0.15 * primary.Terms.Length) + (matches.Length == 1 ? 0.1 : 0)), 2);
        string[] terms = [.. matches.SelectMany(m => m.Terms).Concat(boosters).Distinct()];
        return new Classification(primary.Type.Type, severity, capabilities, confidence, terms, confidence < ReviewBelow, _rules.Model);
    }

    /// <summary>Lower case; Arabic without diacritics or tatweel, with unified alef, teh marbuta, yeh and hamza seats.</summary>
    internal static string Normalize(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var c in value.ToLowerInvariant())
        {
            if (c is >= '\u064B' and <= '\u065F' or '\u0670' or '\u0640')
            {
                continue;
            }

            builder.Append(c switch
            {
                'أ' or 'إ' or 'آ' or 'ٱ' => 'ا',
                'ة' => 'ه',
                'ى' or 'ئ' => 'ي',
                'ؤ' => 'و',
                >= '\u0660' and <= '\u0669' => (char)('0' + (c - '\u0660')),
                _ when char.IsLetterOrDigit(c) => c,
                _ => ' ',
            });
        }

        return MultipleSpaces().Replace(builder.ToString(), " ").Trim();
    }

    /// <summary>Short single words (3 letters or fewer) must match a whole word, with an optional Arabic prefix; longer terms match anywhere.</summary>
    private static bool Contains(string text, string[] tokens, string term) =>
        term.Length > 3 || term.Contains(' ')
            ? text.Contains(term, StringComparison.Ordinal)
            : tokens.Any(token => token.EndsWith(term, StringComparison.Ordinal) && IsArabicPrefix(token.AsSpan(0, token.Length - term.Length)));

    private static bool IsArabicPrefix(ReadOnlySpan<char> value)
    {
        foreach (var prefix in ArabicPrefixes)
        {
            if (value.SequenceEqual(prefix))
            {
                return true;
            }
        }

        return false;
    }

    private int CountCasualties(string text) =>
        _casualties.Matches(text)
            .Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture))
            .DefaultIfEmpty(0)
            .Max();

    [GeneratedRegex(" {2,}")]
    private static partial Regex MultipleSpaces();

    private sealed record Rules(string Model, RuleType[] Types, string[] SeverityBoosters, string[] CasualtyWords, int MassCasualtyThreshold);

    private sealed record RuleType(string Type, Severity Severity, string[] Capabilities, string[] Keywords);
}
