using System.Globalization;
using System.Text;

namespace LearnGreekAPI.Content.Seed;

/// <summary>A word that fell to the "otherwise" branch of 6.3 step 3.</summary>
public sealed record FallbackWord(
    string Reference,
    int Position,
    string Text,
    string Lemma,
    string Strong,
    string Morph,
    string Reason,
    string Source,
    string Code,
    string Candidates);

/// <summary>
/// What the seed did: rows per table, every repaired or skipped input, every word that fell
/// to the "otherwise" branch, unmatched lexicon-only forms and vocabulary entries, list misses,
/// and the comparison of the book decks with <c>bookRareWords.generated.json</c>.
/// </summary>
public sealed class ContentSeedReport
{
    public string SourceHash { get; set; } = string.Empty;
    public int? ContentVersion { get; set; }
    public TimeSpan BuildTime { get; set; }
    public TimeSpan WriteTime { get; set; }

    /// <summary>Whether the content tables were analysed (planner statistics) before the commit.</summary>
    public bool Analyzed { get; set; }
    public bool Written { get; set; }

    /// <summary>Rows per table, in seed order.</summary>
    public List<KeyValuePair<string, int>> RowCounts { get; } = [];

    /// <summary>Category → items. Categories are stable kebab-case names.</summary>
    public SortedDictionary<string, List<string>> Items { get; } = new(StringComparer.Ordinal);

    /// <summary>Counters by name (match methods, outcomes …).</summary>
    public SortedDictionary<string, int> Counters { get; } = new(StringComparer.Ordinal);

    public List<FallbackWord> Fallbacks { get; } = [];

    public void Add(string category, string item)
    {
        if (!Items.TryGetValue(category, out var list))
        {
            Items[category] = list = [];
        }

        list.Add(item);
    }

    public void Count(string counter, int by = 1)
        => Counters[counter] = Counters.GetValueOrDefault(counter) + by;

    public int RowCount(string table) => RowCounts.First(kv => kv.Key == table).Value;

    /// <summary>Category descriptions printed as headings.</summary>
    public static readonly IReadOnlyDictionary<string, string> CategoryTitles = new Dictionary<string, string>
    {
        ["lexicon-code-undecodable"] = "word-usages entries whose code could not be decoded (skipped as parsing sources)",
        ["lexicon-code-description-disagree"] = "word-usages entries whose pronoun code disagrees with their description (description's pronoun type used)",
        ["lexicon-code-lossy"] = "word-usages codes that the schema stores differently (code re-encoded from columns)",
        ["lexicon-gloss-trimmed"] = "word-usages glosses trimmed",
        ["lexicon-gloss-missing"] = "word-usages entries without a gloss",
        ["lexicon-only-unmatched"] = "lexicon-only forms skipped: their Strong's number maps to no USFM lemma or to several",
        ["lexicon-only-duplicate"] = "lexicon-only forms skipped as duplicates of an earlier (spelling, lemma, parsing)",
        ["lemma-gloss-from-spelling"] = "lemmas whose gloss came from word-usages entries for the same spellings that were not used to classify (part of speech differs)",
        ["lemma-gloss-from-strong"] = "lemmas whose gloss came from word-usages entries with the same Strong's number and a spelling within 3 edits",
        ["lemma-gloss-missing"] = "lemmas with no gloss at all (empty string)",
        ["lemma-non-greek-letters"] = "USFM lemmas or words containing non-Greek letters (kept as in the source)",
        ["deponent-dropped-active"] = "words whose lexicon entry is deponent but whose USFM voice is active (seeded as active, not deponent)",
        ["omitted-verses"] = "verse numbers absent from the USFM (no \\v marker; not seeded)",
        ["chapter-verse-counts-differ"] = "chapters whose highest USFM verse differs from books.json chapterVerseCounts (the app's chapterVerseIndex)",
        ["vocabulary-repaired"] = "vocabulary lines repaired",
        ["vocabulary-gloss-trimmed"] = "vocabulary glosses trimmed",
        ["vocabulary-duplicate-skipped"] = "vocabulary duplicate headwords skipped (first occurrence kept)",
        ["vocabulary-skipped"] = "vocabulary lines skipped",
        ["vocabulary-no-lemma"] = "vocabulary entries with no lemma match (LemmaId null)",
        ["vocabulary-several-lemmas"] = "vocabulary entries matching several lemmas (the most frequent lemma kept)",
        ["deck-comparison"] = "book decks compared with learn-koine/src/greek_text/bookRareWords.generated.json",
        ["word-list-duplicate-skipped"] = "word-list items skipped: same list and match key as another item (the lower-case form is kept)",
        ["word-list-not-in-text"] = "word-list items whose match key occurs in no token",
        ["article-token-no-list-item"] = "article tokens with no 'articles' list item (graded strictly by the API)",
        ["preposition-token-no-list-item"] = "preposition tokens with no 'prepositions' list item (quiz falls back to the gloss)",
        ["conjunction-token-no-list-item"] = "conjunction tokens with no 'conjunctions' list item (quiz falls back to the gloss)",
    };

    /// <summary>Writes the report. With <paramref name="full"/> false, long lists show their first items.</summary>
    public void Write(TextWriter w, bool full, int examples = 8)
    {
        var ci = CultureInfo.InvariantCulture;
        w.WriteLine("# Content seed report");
        w.WriteLine();
        w.WriteLine($"Sources hash: {SourceHash}");
        if (Written)
        {
            w.WriteLine($"Content version: {ContentVersion}");
        }
        else
        {
            w.WriteLine("Dry run: nothing written to a database.");
        }

        w.WriteLine(string.Create(ci, $"Time: build {BuildTime.TotalSeconds:0.0} s, write {WriteTime.TotalSeconds:0.0} s{(Analyzed ? " (includes ANALYZE of the content tables)" : "")}"));
        w.WriteLine();
        w.WriteLine("## Rows per table");
        w.WriteLine();
        foreach (var (table, count) in RowCounts)
        {
            w.WriteLine(string.Create(ci, $"- {table}: {count:N0}"));
        }

        w.WriteLine();
        w.WriteLine("## Counters");
        w.WriteLine();
        foreach (var (name, value) in Counters)
        {
            w.WriteLine(string.Create(ci, $"- {name}: {value:N0}"));
        }

        w.WriteLine();
        w.WriteLine(string.Create(ci, $"## Words resolved by the \"otherwise\" branch of 6.3 step 3: {Fallbacks.Count:N0}"));
        w.WriteLine();
        foreach (var group in Fallbacks.GroupBy(f => (f.Reason, f.Source)).OrderByDescending(g => g.Count()).ThenBy(g => g.Key.Reason, StringComparer.Ordinal).ThenBy(g => g.Key.Source, StringComparer.Ordinal))
        {
            w.WriteLine(string.Create(ci, $"### reason {group.Key.Reason}, classified from {group.Key.Source}: {group.Count():N0}"));
            w.WriteLine();
            foreach (var f in full ? group : group.Take(examples))
            {
                w.WriteLine($"- {f.Reference} #{f.Position} {f.Text} (lemma {f.Lemma}, {f.Strong}, {f.Morph}) → {f.Code}; lexicon candidates: {(f.Candidates.Length == 0 ? "none" : f.Candidates)}");
            }

            if (!full && group.Count() > examples)
            {
                w.WriteLine(string.Create(ci, $"- … {group.Count() - examples:N0} more (use --report <path> for the full list)"));
            }

            w.WriteLine();
        }

        foreach (var (category, items) in Items)
        {
            var title = CategoryTitles.TryGetValue(category, out var t) ? t : category;
            w.WriteLine(string.Create(ci, $"## {title}: {items.Count:N0}"));
            w.WriteLine();
            var limit = full || category == "deck-comparison" ? int.MaxValue : examples;
            foreach (var item in items.Take(limit))
            {
                w.WriteLine("- " + item);
            }

            if (items.Count > limit)
            {
                w.WriteLine(string.Create(ci, $"- … {items.Count - limit:N0} more"));
            }

            w.WriteLine();
        }
    }

    public override string ToString()
    {
        var sb = new StringBuilder();
        using var w = new StringWriter(sb, CultureInfo.InvariantCulture);
        Write(w, full: false);
        return sb.ToString();
    }
}
