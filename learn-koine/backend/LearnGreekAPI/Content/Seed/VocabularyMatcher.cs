using System.Text.RegularExpressions;
using LearnGreekAPI.Models.Data.Content;

namespace LearnGreekAPI.Content.Seed;

/// <summary>
/// Matches each vocabulary headword to a lemma with the fallbacks of
/// <c>scripts/generateBookRareWords.mjs</c> (content-schema.md 6.2 step 8), in its order:
/// lemma spelling, a form of the text or lexicon, <c>-ομαι</c> → <c>-ω</c>, a gloss that
/// belongs to exactly one lemma, and a close spelling with an overlapping gloss. Spellings
/// are compared by <see cref="GreekText.FoldKey"/>, as the generator's <c>normalizeGreek</c>.
/// Where several lemmas match, the most frequent is kept (the generator kept all of them).
/// </summary>
internal sealed partial class VocabularyMatcher
{
    private readonly ContentSeedData _data;
    private readonly ContentSeedReport _report;
    private readonly Dictionary<string, List<Lemma>> _lemmasByFold;
    private readonly Dictionary<string, HashSet<int>> _lemmaIdsByFormFold;
    private readonly Dictionary<string, HashSet<int>> _lemmaIdsByGloss;
    private readonly Dictionary<int, Lemma> _lemmaById;
    private readonly Dictionary<int, HashSet<string>> _formFoldsByLemma;

    public VocabularyMatcher(ContentSeedData data, IReadOnlyList<LexiconEntry> lexicon, ContentSeedReport report, IEnumerable<(string Gloss, int LemmaId)> tokenGlosses)
    {
        _data = data;
        _report = report;
        _lemmaById = data.Lemmas.ToDictionary(l => l.Id);
        _lemmasByFold = data.Lemmas.GroupBy(l => l.FoldKey).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);

        _lemmaIdsByFormFold = new(StringComparer.Ordinal);
        _formFoldsByLemma = [];
        foreach (var f in data.WordForms)
        {
            Add(_lemmaIdsByFormFold, f.FoldKey, f.LemmaId);
            (_formFoldsByLemma.TryGetValue(f.LemmaId, out var s) ? s : _formFoldsByLemma[f.LemmaId] = new(StringComparer.Ordinal)).Add(f.FoldKey);
        }

        // Lexicon forms that are not word forms (no lemma could be given) still point to a
        // Strong's number, as in the generator.
        var lemmasByStrong = data.Lemmas.GroupBy(l => l.StrongNumber).ToDictionary(g => g.Key, g => g.Select(l => l.Id).ToList());
        foreach (var e in lexicon)
        {
            var fold = GreekText.FoldKey(e.Form);
            if (!_lemmaIdsByFormFold.ContainsKey(fold) && e.StrongNumber is { } sn && lemmasByStrong.TryGetValue(sn, out var ids))
            {
                foreach (var id in ids)
                {
                    Add(_lemmaIdsByFormFold, fold, id);
                }
            }
        }

        _lemmaIdsByGloss = new(StringComparer.Ordinal);
        foreach (var (gloss, lemmaId) in tokenGlosses)
        {
            Add(_lemmaIdsByGloss, NormalizeEnglish(gloss), lemmaId);
        }

        foreach (var l in data.Lemmas.Where(l => l.Gloss.Length > 0))
        {
            Add(_lemmaIdsByGloss, NormalizeEnglish(l.Gloss), l.Id);
        }
    }

    private static void Add<T>(Dictionary<string, HashSet<T>> d, string key, T value)
    {
        if (key.Length == 0)
        {
            return;
        }

        (d.TryGetValue(key, out var s) ? s : d[key] = []).Add(value);
    }

    public void MatchAll()
    {
        foreach (var entry in _data.VocabularyEntries)
        {
            var (ids, method) = Match(entry);
            if (ids.Count == 0)
            {
                _report.Add("vocabulary-no-lemma", $"{entry.Headword} \"{entry.Gloss}\" ({entry.Frequency})");
                _report.Count("vocabulary-match-none");
                continue;
            }

            _report.Count("vocabulary-match-" + method);
            var chosen = ids.Select(id => _lemmaById[id]).OrderByDescending(l => l.Frequency).ThenBy(l => l.Id).First();
            if (ids.Count > 1)
            {
                _report.Add("vocabulary-several-lemmas",
                    $"{entry.Headword} ({method}): {string.Join(", ", ids.Select(id => _lemmaById[id]).OrderBy(l => l.Id).Select(l => $"{l.Text} G{l.StrongNumber}"))} → {chosen.Text} G{chosen.StrongNumber}");
            }

            entry.LemmaId = chosen.Id;
        }
    }

    private (IReadOnlyCollection<int> Ids, string Method) Match(VocabularyEntry entry)
    {
        var fold = entry.FoldKey;
        if (_lemmasByFold.TryGetValue(fold, out var lemmas))
        {
            // Accents tell εἷς from εἰς and τὶς from τίς: prefer the lemmas spelled exactly so.
            var exact = lemmas.Where(l => l.MatchKey == entry.MatchKey).ToList();
            return ((exact.Count > 0 ? exact : lemmas).Select(l => l.Id).ToList(), "lemma");
        }

        if (_lemmaIdsByFormFold.TryGetValue(fold, out var formIds))
        {
            return (formIds, "form");
        }

        if (fold.EndsWith("ομαι", StringComparison.Ordinal) && _lemmasByFold.TryGetValue(fold[..^4] + "ω", out var dep))
        {
            return (dep.Select(l => l.Id).ToList(), "deponent-lemma");
        }

        if (_lemmaIdsByGloss.TryGetValue(NormalizeEnglish(entry.Gloss), out var glossIds) && glossIds.Count == 1)
        {
            return (glossIds, "unique-gloss");
        }

        var words = MeaningfulGlossWords(entry.Gloss).ToHashSet(StringComparer.Ordinal);
        var candidates = new List<(int Id, int Overlap, int Distance)>();
        if (words.Count > 0)
        {
            foreach (var lemma in _data.Lemmas)
            {
                var overlap = MeaningfulGlossWords(lemma.Gloss).Count(words.Contains);
                if (overlap == 0)
                {
                    continue;
                }

                var distance = EditDistance(fold, lemma.FoldKey);
                foreach (var f in _formFoldsByLemma.GetValueOrDefault(lemma.Id) ?? [])
                {
                    distance = Math.Min(distance, EditDistance(fold, f));
                }

                candidates.Add((lemma.Id, overlap, distance));
            }
        }

        candidates.Sort((a, b) => a.Overlap != b.Overlap ? b.Overlap.CompareTo(a.Overlap)
            : a.Distance != b.Distance ? a.Distance.CompareTo(b.Distance) : a.Id.CompareTo(b.Id));
        if (candidates.Count > 0)
        {
            var best = candidates[0];
            var next = candidates.Count > 1 ? candidates[1] : default((int, int, int)?);
            if (best.Distance <= 2 && (next is null || best.Overlap > next.Value.Item2 || best.Distance < next.Value.Item3))
            {
                return ([best.Id], "close-spelling");
            }
        }

        return ([], "none");
    }

    [GeneratedRegex(@"[;()\[\]]")]
    private static partial Regex EnglishPunctuation();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"[^a-z\s]")]
    private static partial Regex NonLetters();

    private static readonly HashSet<string> StopWords =
        ["the", "and", "for", "from", "with", "one", "another", "into", "that", "this", "who", "which"];

    internal static string NormalizeEnglish(string value)
        => Spaces().Replace(EnglishPunctuation().Replace(value.ToLowerInvariant(), ""), " ").Trim();

    internal static IEnumerable<string> MeaningfulGlossWords(string value)
        => Spaces().Split(NonLetters().Replace(NormalizeEnglish(value), " "))
            .Where(w => w.Length > 2 && !StopWords.Contains(w));

    internal static int EditDistance(string left, string right)
    {
        var row = new int[right.Length + 1];
        for (var j = 0; j <= right.Length; j++)
        {
            row[j] = j;
        }

        for (var i = 1; i <= left.Length; i++)
        {
            var diagonal = row[0];
            row[0] = i;
            for (var j = 1; j <= right.Length; j++)
            {
                var above = row[j];
                row[j] = Math.Min(Math.Min(row[j] + 1, row[j - 1] + 1), diagonal + (left[i - 1] == right[j - 1] ? 0 : 1));
                diagonal = above;
            }
        }

        return row[right.Length];
    }
}
