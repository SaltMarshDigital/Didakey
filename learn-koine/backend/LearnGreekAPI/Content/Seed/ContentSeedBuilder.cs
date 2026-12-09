using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using LearnGreekAPI.Models.Data.Content;

namespace LearnGreekAPI.Content.Seed;

/// <summary>Every row the seed writes, with ids assigned, built in memory from the inputs.</summary>
public sealed class ContentSeedData
{
    public List<Book> Books { get; } = [];
    public List<Verse> Verses { get; } = [];
    public List<Lemma> Lemmas { get; } = [];
    public List<Parsing> Parsings { get; } = [];
    public List<WordForm> WordForms { get; } = [];
    public List<Token> Tokens { get; } = [];
    public List<VocabularyEntry> VocabularyEntries { get; } = [];
    public List<VocabularyDeck> VocabularyDecks { get; } = [];
    public List<VocabularyDeckEntry> VocabularyDeckEntries { get; } = [];
    public List<WordList> WordLists { get; } = [];
    public List<WordListItem> WordListItems { get; } = [];
    public List<Paradigm> Paradigms { get; } = [];
    public List<ParadigmCell> ParadigmCells { get; } = [];

    /// <summary>The ContentAreas ids; each gets the release version.</summary>
    public static readonly string[] AreaIds = ["text", "vocabulary", "grammar", "all"];
}

/// <summary>
/// Builds the content rows from the seed inputs (content-schema.md section 6.2, steps 2 to 12;
/// step 1, the release, is written by <see cref="ContentSeeder"/>). Pure and deterministic:
/// rows are produced in a fixed order (books by sort order, verses and words in text order,
/// list files in source order) and ids are assigned from 1 in that order.
/// </summary>
public sealed class ContentSeedBuilder
{
    private readonly SeedInputs _in;
    private readonly ContentSeedReport _report;
    private readonly ContentSeedData _data = new();

    private ContentSeedBuilder(SeedInputs inputs, ContentSeedReport report)
    {
        _in = inputs;
        _report = report;
    }

    public static (ContentSeedData Data, ContentSeedReport Report) Build(SeedInputs inputs)
    {
        var sw = Stopwatch.StartNew();
        var report = new ContentSeedReport { SourceHash = inputs.SourceHash };
        var builder = new ContentSeedBuilder(inputs, report);
        builder.Run();
        report.BuildTime = sw.Elapsed;
        return (builder._data, report);
    }

    /// <summary>USFM code → OSIS code for the 27 books; public for the book-alias tests.</summary>
    public static readonly IReadOnlyDictionary<string, string> OsisCodes = new Dictionary<string, string>
    {
        ["MAT"] = "Matt", ["MRK"] = "Mark", ["LUK"] = "Luke", ["JHN"] = "John", ["ACT"] = "Acts", ["ROM"] = "Rom",
        ["1CO"] = "1Cor", ["2CO"] = "2Cor", ["GAL"] = "Gal", ["EPH"] = "Eph", ["PHP"] = "Phil", ["COL"] = "Col",
        ["1TH"] = "1Thess", ["2TH"] = "2Thess", ["1TI"] = "1Tim", ["2TI"] = "2Tim", ["TIT"] = "Titus", ["PHM"] = "Phlm",
        ["HEB"] = "Heb", ["JAS"] = "Jas", ["1PE"] = "1Pet", ["2PE"] = "2Pet", ["1JN"] = "1John", ["2JN"] = "2John",
        ["3JN"] = "3John", ["JUD"] = "Jude", ["REV"] = "Rev",
    };

    // ---- working state -------------------------------------------------------------------

    private sealed record TokenWork(Book Book, UsfmVerse Verse, int Position, UsfmWord Word, SrMorph Morph)
    {
        public Analysis? Analysis { get; set; }
        public string? FallbackReason { get; set; }
        public string LemmaKey => GreekText.Normalize(Word.Lemma) + "|" + Word.Strong;
        public string Reference => $"{Book.Name} {Verse.Chapter}:{Verse.Number}";
    }

    private readonly List<LexiconEntry> _lexicon = [];
    private readonly Dictionary<string, (int Id, ParsingSpec Spec)> _parsings = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Lemma> _lemmasByKey = new(StringComparer.Ordinal);
    private readonly List<TokenWork> _tokens = [];
    private WordAnalyzer _analyzer = null!;
    private readonly Dictionary<int, Dictionary<int, int>> _lemmaCountsByBook = [];

    private void Run()
    {
        BuildBooks();
        LoadLexicon();
        RegisterLexiconParsings();
        AnalyzeTokens();
        BuildLemmas();
        BuildTextRows();
        BuildVocabulary();
        BuildDecks();
        BuildWordLists();
        CheckListCoverage();
        BuildParadigms();
        FinishParsings();

        var d = _data;
        _report.RowCounts.AddRange(
        [
            new("ContentReleases", 1),
            new("ContentAreas", ContentSeedData.AreaIds.Length),
            new("Books", d.Books.Count),
            new("Parsings", d.Parsings.Count),
            new("Lemmas", d.Lemmas.Count),
            new("Verses", d.Verses.Count),
            new("WordForms", d.WordForms.Count),
            new("Tokens", d.Tokens.Count),
            new("VocabularyEntries", d.VocabularyEntries.Count),
            new("VocabularyDecks", d.VocabularyDecks.Count),
            new("VocabularyDeckEntries", d.VocabularyDeckEntries.Count),
            new("WordLists", d.WordLists.Count),
            new("WordListItems", d.WordListItems.Count),
            new("Paradigms", d.Paradigms.Count),
            new("ParadigmCells", d.ParadigmCells.Count),
        ]);
    }

    // ---- step 2: books -------------------------------------------------------------------

    private void BuildBooks()
    {
        var usfmByCode = new Dictionary<string, UsfmBook>(StringComparer.Ordinal);
        foreach (var b in _in.UsfmBooks)
        {
            if (!usfmByCode.TryAdd(b.Code, b))
            {
                throw new InvalidDataException($"Two USFM files have \\id {b.Code}.");
            }
        }

        foreach (var rec in _in.Books.Books.OrderBy(b => b.SortOrder))
        {
            if (!usfmByCode.Remove(rec.UsfmCode, out var usfm))
            {
                throw new InvalidDataException($"books.json book {rec.Id} ({rec.UsfmCode}) has no USFM file.");
            }

            if (!OsisCodes.TryGetValue(rec.UsfmCode, out var osis))
            {
                throw new InvalidDataException($"No OSIS code for {rec.UsfmCode}.");
            }

            _data.Books.Add(new Book
            {
                Id = rec.Id,
                UsfmCode = rec.UsfmCode,
                OsisCode = osis,
                Name = GreekText.Normalize(rec.Name),
                GreekTitle = GreekText.Normalize(usfm.Title),
                GreekShortTitle = GreekText.Normalize(rec.GreekShortTitle),
                SortOrder = rec.SortOrder,
                ChapterCount = (short)usfm.ChapterCount,
            });

            // Omitted verses and the app's verse menu (books.json chapterVerseCounts).
            foreach (var chapter in usfm.Verses.GroupBy(v => v.Chapter))
            {
                var numbers = chapter.Select(v => v.Number).ToHashSet();
                var last = numbers.Max();
                var missing = Enumerable.Range(1, last).Where(n => !numbers.Contains(n)).ToList();
                if (missing.Count > 0)
                {
                    _report.Add("omitted-verses", $"{rec.Name} {chapter.Key}: {string.Join(", ", missing)}");
                }

                var app = chapter.Key <= rec.ChapterVerseCounts.Count ? rec.ChapterVerseCounts[chapter.Key - 1] : 0;
                if (app != last)
                {
                    _report.Add("chapter-verse-counts-differ", $"{rec.Name} {chapter.Key}: app {app}, USFM highest verse {last}");
                }
            }
        }

        if (usfmByCode.Count > 0)
        {
            throw new InvalidDataException($"USFM books not in books.json: {string.Join(", ", usfmByCode.Keys)}.");
        }
    }

    // ---- lexicon -------------------------------------------------------------------------

    private static readonly Dictionary<string, string> PronounLabels = new()
    {
        ["Personal pronoun"] = "personal", ["Relative pronoun"] = "relative", ["Demonstrative pronoun"] = "demonstrative",
        ["Reflexive pronoun"] = "reflexive", ["Reciprocal pronoun"] = "reciprocal", ["reCiprocal pronoun"] = "reciprocal",
        ["Possessive pronoun"] = "possessive", ["Interrogative pronoun"] = "interrogative", ["indefinite pronoun"] = "indefinite",
        ["Correlative pronoun"] = "correlative", ["Correlative or interrogative pronoun"] = "interrogative",
    };

    private void LoadLexicon()
    {
        var index = 0;
        foreach (var rec in _in.WordUsages.Entries)
        {
            index++;
            var form = GreekText.Normalize(rec.Form);
            if (rec.Code is null)
            {
                _report.Add("lexicon-code-undecodable", $"{form}: no code");
                continue;
            }

            ParsingSpec spec;
            try
            {
                spec = RobinsonCode.Decode(rec.Code);
                _ = spec.Code;
            }
            catch (Exception ex) when (ex is FormatException or ArgumentException)
            {
                _report.Add("lexicon-code-undecodable", $"{form}: {ex.Message}");
                continue;
            }

            var description = rec.Description?.Trim();
            var label = description?.Split(", ")[0];
            if (spec.PartOfSpeech == "pronoun" && label is not null
                && PronounLabels.TryGetValue(label, out var described) && described != spec.Subtype)
            {
                _report.Add("lexicon-code-description-disagree", $"{form}: {rec.Code}｜{rec.Description} → {described}");
                spec = spec with
                {
                    Subtype = described,
                    PossessorNumber = described == "possessive" ? spec.PossessorNumber ?? "singular" : null,
                    Person = described is "personal" or "reflexive" or "possessive" ? spec.Person : null,
                };
            }

            var code = rec.Code.Trim();
            if (spec.Code != code)
            {
                _report.Count("lexicon-codes-re-encoded");
            }

            int? strong = null;
            if (rec.Gn is { Length: > 1 } gn && int.TryParse(gn.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var n))
            {
                strong = n;
            }

            var gloss = rec.Gloss?.Trim();
            if (rec.Gloss is not null && gloss != rec.Gloss)
            {
                _report.Add("lexicon-gloss-trimmed", $"{form}: \"{rec.Gloss}\"");
            }

            if (string.IsNullOrEmpty(gloss))
            {
                _report.Add("lexicon-gloss-missing", form);
                gloss = null;
            }

            _lexicon.Add(new LexiconEntry(index, form, GreekText.MatchKey(form), code, spec, strong, gloss) { Description = description });
        }

        // One line per distinct lossy code, for the record.
        foreach (var g in _lexicon.Where(e => e.Spec.Code != e.Code).GroupBy(e => (e.Code, Stored: e.Spec.Code)).OrderBy(g => g.Key.Code, StringComparer.Ordinal))
        {
            _report.Add("lexicon-code-lossy", $"{g.Key.Code} → {g.Key.Stored} ({g.Count()} entries, e.g. {g.First().Form})");
        }
    }

    private int ParsingId(ParsingSpec spec)
    {
        var code = spec.Code;
        if (_parsings.TryGetValue(code, out var existing))
        {
            return existing.Id;
        }

        var id = _parsings.Count + 1;
        _parsings[code] = (id, spec);
        return id;
    }

    private void RegisterLexiconParsings()
    {
        foreach (var e in _lexicon)
        {
            ParsingId(e.Spec);
        }

        _report.Count("parsings-from-lexicon-codes", _parsings.Count);
    }

    // ---- step 7 analysis (6.3) -----------------------------------------------------------

    private void AnalyzeTokens()
    {
        var analyzer = _analyzer = new WordAnalyzer(_lexicon);
        var usfmByCode = _in.UsfmBooks.ToDictionary(b => b.Code, StringComparer.Ordinal);
        foreach (var book in _data.Books)
        {
            var usfm = usfmByCode[book.UsfmCode];
            foreach (var verse in usfm.Verses)
            {
                var position = 0;
                foreach (var word in verse.Words)
                {
                    position++;
                    var t = new TokenWork(book, verse, position, word, SrMorph.Parse(word.Morph));
                    t.Analysis = analyzer.Analyze(word, t.Morph, out var reason);
                    t.FallbackReason = reason;
                    _tokens.Add(t);
                    CheckLetters(word.Lemma, "lemma", t);
                    CheckLetters(word.Text, "word", t);
                }
            }
        }

        // Lemma-level votes from the words the lexicon classified.
        var lemmaVotes = new Dictionary<string, Dictionary<Classification, int>>(StringComparer.Ordinal);
        var verbVotes = new Dictionary<string, Dictionary<(bool, bool, bool), int>>(StringComparer.Ordinal);
        foreach (var t in _tokens.Where(t => t.Analysis is not null))
        {
            var s = t.Analysis!.Spec;
            var cls = new Classification(s.PartOfSpeech, s.Subtype,
                PossessorPerson: s.Subtype == "possessive" ? s.Person : null, PossessorNumber: s.PossessorNumber);
            Increment(lemmaVotes, t.LemmaKey, cls);
            if (s.PartOfSpeech == "verb")
            {
                Increment(verbVotes, VerbVoteKey(t.LemmaKey, s.Tense!, s.Voice == "active"), (s.IsDeponent, s.IsSecondForm, s.Voice == "middle-passive"));
            }
        }

        foreach (var t in _tokens.Where(t => t.Analysis is null))
        {
            Classification? vote = null;
            if (lemmaVotes.TryGetValue(t.LemmaKey, out var votes))
            {
                vote = Top(votes, c => c.LemmaKey + "/" + c.PossessorPerson + c.PossessorNumber);
                if (vote.PartOfSpeech == "verb" && t.Morph.Tense is not null
                    && verbVotes.TryGetValue(VerbVoteKey(t.LemmaKey, t.Morph.Tense, t.Morph.Voice == "active"), out var vv))
                {
                    var (dep, second, shared) = Top(vv, k => k.ToString());
                    vote = vote with { IsDeponent = dep, IsSecondForm = second, Tense = t.Morph.Tense, SharedMiddlePassive = shared };
                }
            }

            t.Analysis = WordAnalyzer.Fallback(t.Word, t.Morph, t.FallbackReason!, vote);
            var candidates = analyzer.Candidates(t.Word.Text);
            _report.Fallbacks.Add(new FallbackWord(
                t.Reference, t.Position, t.Word.Text, t.Word.Lemma, t.Word.Strong, t.Word.Morph,
                t.FallbackReason!, t.Analysis.FallbackSource!, t.Analysis.Spec.Code,
                string.Join("; ", candidates.Select(c => $"{c.Form} {c.Code} G{c.StrongNumber}"))));
        }

        foreach (var t in _tokens)
        {
            _report.Count("words-" + t.Analysis!.Outcome switch
            {
                AnalysisOutcome.StrongMatch => "lexicon-strong-match",
                AnalysisOutcome.CompatibleMatch => "lexicon-compatible-match",
                _ => "otherwise-branch",
            });
            if (t.Analysis.DroppedDeponent)
            {
                _report.Add("deponent-dropped-active", $"{t.Reference} #{t.Position} {t.Word.Text} ({t.Word.Morph}; lexicon {t.Analysis.Entry?.Code})");
            }

            if (t.Analysis.Entry is { } e && e.Spec.PartOfSpeech != PartOfSpeechClass(t.Morph.PartOfSpeech))
            {
                _report.Count($"words-pos-usfm-{t.Morph.PartOfSpeech}-lexicon-{e.Spec.PartOfSpeech}");
            }
        }
    }

    private static string PartOfSpeechClass(char usfm) => usfm switch
    {
        'N' => "noun", 'A' or 'S' => "adjective", 'E' => "article", 'R' => "pronoun", 'V' => "verb",
        'P' => "preposition", 'C' => "conjunction", 'D' => "adverb", 'T' => "particle", 'I' => "interjection", _ => "?",
    };

    private readonly HashSet<string> _reportedLetters = new(StringComparer.Ordinal);

    private void CheckLetters(string s, string what, TokenWork t)
    {
        foreach (var ch in s)
        {
            if (ch is >= 'A' and <= 'Z' or >= 'a' and <= 'z')
            {
                if (_reportedLetters.Add(what + s))
                {
                    _report.Add("lemma-non-greek-letters", $"{what} '{s}' at {t.Reference} (contains Latin '{ch}')");
                }

                return;
            }
        }
    }

    private static string VerbVoteKey(string lemmaKey, string tense, bool active) => $"{lemmaKey}|{tense}|{(active ? "a" : "mp")}";

    private static void Increment<TKey, TValue>(Dictionary<TKey, Dictionary<TValue, int>> d, TKey key, TValue value)
        where TKey : notnull where TValue : notnull
    {
        if (!d.TryGetValue(key, out var inner))
        {
            d[key] = inner = [];
        }

        inner[value] = inner.GetValueOrDefault(value) + 1;
    }

    /// <summary>Most common value; ties broken by an ordinal key so the result never depends on hash order.</summary>
    private static T Top<T>(Dictionary<T, int> counts, Func<T, string> tieKey) where T : notnull
        => counts.OrderByDescending(kv => kv.Value).ThenBy(kv => tieKey(kv.Key), StringComparer.Ordinal).First().Key;

    // ---- step 4: lemmas ------------------------------------------------------------------

    private void BuildLemmas()
    {
        var glossVotes = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
        var posVotes = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
        foreach (var t in _tokens)
        {
            if (!_lemmasByKey.TryGetValue(t.LemmaKey, out var lemma))
            {
                var text = GreekText.Normalize(t.Word.Lemma);
                lemma = new Lemma
                {
                    Id = _lemmasByKey.Count + 1,
                    Text = text,
                    MatchKey = GreekText.MatchKey(text),
                    FoldKey = GreekText.FoldKey(text),
                    StrongNumber = t.Word.StrongNumber,
                    StrongSuffix = t.Word.StrongSuffix,
                };
                _lemmasByKey[t.LemmaKey] = lemma;
                _data.Lemmas.Add(lemma);
            }

            lemma.Frequency++;
            Increment(posVotes, t.LemmaKey, t.Analysis!.Spec.PartOfSpeech);
            if (t.Analysis.Entry?.Gloss is { } g)
            {
                Increment(glossVotes, t.LemmaKey, g);
            }

            var bookCounts = _lemmaCountsByBook.TryGetValue(t.Book.Id, out var bc) ? bc : _lemmaCountsByBook[t.Book.Id] = [];
            bookCounts[lemma.Id] = bookCounts.GetValueOrDefault(lemma.Id) + 1;
        }

        // Fallback glosses for lemmas none of whose words was classified by a lexicon entry:
        // first the entries for the same spellings (rejected for part of speech, e.g. adverbial
        // πρῶτον has only the adjective entry), then entries with the lemma's Strong's number
        // whose spelling is close to one of the lemma's words (the lexicon uses STEPBible
        // numbers, which differ from the USFM's for some words, so the number alone is not trusted).
        var spellingGlossVotes = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
        var foldsByLemma = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var t in _tokens)
        {
            (foldsByLemma.TryGetValue(t.LemmaKey, out var folds) ? folds : foldsByLemma[t.LemmaKey] = new(StringComparer.Ordinal))
                .Add(GreekText.FoldKey(t.Word.Text));
            if (glossVotes.ContainsKey(t.LemmaKey))
            {
                continue;
            }

            foreach (var c in _analyzer.Candidates(t.Word.Text).Where(c => c.Gloss is not null))
            {
                Increment(spellingGlossVotes, t.LemmaKey, c.Gloss!);
            }
        }

        var lexiconByStrong = _lexicon.Where(e => e.StrongNumber is not null && e.Gloss is not null)
            .GroupBy(e => e.StrongNumber!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var (key, lemma) in _lemmasByKey)
        {
            lemma.PartOfSpeech = Top(posVotes[key], s => s);
            if (glossVotes.TryGetValue(key, out var gv))
            {
                lemma.Gloss = Top(gv, s => s);
            }
            else if (spellingGlossVotes.TryGetValue(key, out var sv))
            {
                lemma.Gloss = Top(sv, s => s);
                _report.Add("lemma-gloss-from-spelling", $"{lemma.Text} G{lemma.StrongNumber}: \"{lemma.Gloss}\"");
            }
            else if (lexiconByStrong.TryGetValue(lemma.StrongNumber, out var byStrong)
                && byStrong.Where(e => foldsByLemma[key].Append(lemma.FoldKey).Any(f => VocabularyMatcher.EditDistance(f, GreekText.FoldKey(e.Form)) <= 3)).ToList() is { Count: > 0 } close)
            {
                lemma.Gloss = Top(close.GroupBy(e => e.Gloss!).ToDictionary(x => x.Key, x => x.Count()), s => s);
                _report.Add("lemma-gloss-from-strong", $"{lemma.Text} G{lemma.StrongNumber}: \"{lemma.Gloss}\" (from {close[0].Form})");
            }
            else
            {
                lemma.Gloss = string.Empty;
                _report.Add("lemma-gloss-missing", $"{lemma.Text} G{lemma.StrongNumber} ({lemma.Frequency} tokens)");
            }
        }
    }

    // ---- steps 5 to 7: verses, word forms, tokens ----------------------------------------

    private void BuildTextRows()
    {
        var formsByKey = new Dictionary<(string, int, int), (WordForm Form, Dictionary<string, int> Spellings, Dictionary<string, int> Glosses)>();
        Verse? verse = null;
        UsfmVerse? currentVerse = null;
        var verseText = new List<string>();
        var textKeys = new HashSet<string>(StringComparer.Ordinal);

        void CloseVerse()
        {
            if (verse is null)
            {
                return;
            }

            verse.Text = string.Join(' ', verseText);
            verse.TokenCount = (short)verseText.Count;
            verseText.Clear();
        }

        foreach (var t in _tokens)
        {
            if (!ReferenceEquals(t.Verse, currentVerse))
            {
                CloseVerse();
                currentVerse = t.Verse;
                verse = new Verse
                {
                    Id = _data.Verses.Count + 1,
                    BookId = t.Book.Id,
                    Chapter = (short)t.Verse.Chapter,
                    VerseNumber = (short)t.Verse.Number,
                    Ref = Verse.ComputeRef(t.Book.Id, t.Verse.Chapter, t.Verse.Number),
                };
                _data.Verses.Add(verse);
            }

            var text = GreekText.Normalize(t.Word.Text);
            var matchKey = GreekText.MatchKey(text);
            textKeys.Add(matchKey);
            var lemma = _lemmasByKey[t.LemmaKey];
            var parsingId = ParsingId(t.Analysis!.Spec);
            var key = (matchKey, lemma.Id, parsingId);
            if (!formsByKey.TryGetValue(key, out var wf))
            {
                wf = (new WordForm { Id = _data.WordForms.Count + 1, MatchKey = matchKey, LemmaId = lemma.Id, ParsingId = parsingId }, [], []);
                formsByKey[key] = wf;
                _data.WordForms.Add(wf.Form);
            }

            wf.Form.Frequency++;
            wf.Spellings[text] = wf.Spellings.GetValueOrDefault(text) + 1;
            if (t.Analysis.Entry?.Gloss is { } g)
            {
                wf.Glosses[g] = wf.Glosses.GetValueOrDefault(g) + 1;
            }

            var prefix = GreekText.Normalize(t.Word.Prefix);
            var suffix = GreekText.Normalize(t.Word.Suffix);
            _data.Tokens.Add(new Token
            {
                Id = _data.Tokens.Count + 1,
                VerseId = verse!.Id,
                Position = (short)t.Position,
                Text = text,
                Prefix = prefix,
                Suffix = suffix,
                WordFormId = wf.Form.Id,
                SourceMorph = t.Word.Morph,
                SourceStrong = t.Word.Strong,
            });
            verseText.Add(prefix + text + suffix);
        }

        CloseVerse();

        var lemmaById = _data.Lemmas.ToDictionary(l => l.Id);
        foreach (var (form, spellings, glosses) in formsByKey.Values)
        {
            var lemma = lemmaById[form.LemmaId];
            form.Text = IsProper(lemma) ? Top(spellings, s => s) : form.MatchKey;
            form.FoldKey = GreekText.FoldKey(form.Text);
            if (glosses.Count > 0)
            {
                var g = Top(glosses, s => s);
                form.Gloss = g == lemma.Gloss ? null : g;
            }
        }

        // Lexicon-only forms (6.2 step 6): entries whose spelling occurs nowhere in the text.
        var lemmasByStrong = _data.Lemmas.GroupBy(l => l.StrongNumber).ToDictionary(g => g.Key, g => g.ToList());
        var lexiconOnly = 0;
        foreach (var e in _lexicon)
        {
            if (textKeys.Contains(e.MatchKey))
            {
                continue;
            }

            lexiconOnly++;
            var candidates = e.StrongNumber is { } sn && lemmasByStrong.TryGetValue(sn, out var ls) ? ls : [];
            if (candidates.Count != 1)
            {
                _report.Add("lexicon-only-unmatched",
                    $"{e.Form} {e.Code} G{e.StrongNumber}: {(candidates.Count == 0 ? "no USFM lemma has this number" : "several lemmas: " + string.Join(", ", candidates.Select(l => l.Text)))}");
                continue;
            }

            var lemma = candidates[0];
            var parsingId = ParsingId(e.Spec);
            var key = (e.MatchKey, lemma.Id, parsingId);
            if (formsByKey.ContainsKey(key))
            {
                _report.Add("lexicon-only-duplicate", $"{e.Form} {e.Code}");
                continue;
            }

            var text = IsProper(lemma) ? e.Form : e.MatchKey;
            var form = new WordForm
            {
                Id = _data.WordForms.Count + 1,
                Text = text,
                MatchKey = e.MatchKey,
                FoldKey = GreekText.FoldKey(text),
                LemmaId = lemma.Id,
                ParsingId = parsingId,
                Gloss = e.Gloss == lemma.Gloss ? null : e.Gloss,
                Frequency = 0,
            };
            formsByKey[key] = (form, [], []);
            _data.WordForms.Add(form);
            _report.Count("lexicon-only-forms-seeded");
        }

        _report.Count("lexicon-only-entries", lexiconOnly);
    }

    private static bool IsProper(Lemma lemma) => lemma.Text.Length > 0 && char.IsUpper(lemma.Text[0]);

    // ---- step 8: vocabulary --------------------------------------------------------------

    private void BuildVocabulary()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rec in _in.Vocabulary.Entries.OrderBy(r => r.SortOrder))
        {
            var headword = GreekText.Normalize(rec.Headword);
            if (!seen.Add(headword))
            {
                _report.Add("vocabulary-duplicate-skipped", $"line {rec.Line} {headword} (first kept)");
                continue;
            }

            var gloss = rec.Gloss;
            var frequency = rec.Frequency;
            if (rec.Issues?.Any(i => i.Code == "malformed-line") == true && frequency is null && gloss is not null)
            {
                // The missing tab before the frequency: "they have, hold 708".
                var lastSpace = gloss.TrimEnd().LastIndexOf(' ');
                if (lastSpace > 0 && int.TryParse(gloss.AsSpan(lastSpace + 1).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var f))
                {
                    _report.Add("vocabulary-repaired", $"line {rec.Line} {headword}: \"{rec.Raw ?? gloss}\" → gloss \"{gloss[..lastSpace].Trim()}\", frequency {f}");
                    gloss = gloss[..lastSpace];
                    frequency = f;
                }
            }

            if (gloss is null || frequency is null)
            {
                _report.Add("vocabulary-skipped", $"line {rec.Line} {headword}: {(gloss is null ? "no gloss" : "no frequency")}");
                seen.Remove(headword);
                continue;
            }

            var trimmed = GreekText.Normalize(gloss.Trim());
            if (trimmed != gloss)
            {
                _report.Add("vocabulary-gloss-trimmed", $"line {rec.Line} {headword}: \"{gloss}\"");
            }

            var first = headword.Split(',')[0].Trim();
            _data.VocabularyEntries.Add(new VocabularyEntry
            {
                Id = _data.VocabularyEntries.Count + 1,
                Headword = headword,
                MatchKey = GreekText.MatchKey(first),
                FoldKey = GreekText.FoldKey(first),
                Gloss = trimmed,
                Frequency = frequency.Value,
                SortOrder = rec.SortOrder,
            });
        }

        new VocabularyMatcher(_data, _lexicon, _report, GlossLemmaPairs()).MatchAll();
    }

    /// <summary>(gloss, lemma id) for every token whose lexicon entry has a gloss.</summary>
    private IEnumerable<(string Gloss, int LemmaId)> GlossLemmaPairs()
    {
        foreach (var t in _tokens)
        {
            if (t.Analysis!.Entry?.Gloss is { } g)
            {
                yield return (g, _lemmasByKey[t.LemmaKey].Id);
            }
        }
    }

    // ---- step 9: decks -------------------------------------------------------------------

    private void BuildDecks()
    {
        var bands = new (string Id, string Name, int Min, int? Max, string Description)[]
        {
            ("general:most-common", "Most Common", 500, null, "500+ occurrences"),
            ("general:more-common", "More Common", 250, 499, "250–499 occurrences"),
            ("general:common", "Common", 50, 249, "50–249 occurrences"),
        };

        short deckOrder = 0;
        foreach (var band in bands)
        {
            var deck = new VocabularyDeck
            {
                Id = band.Id, Kind = "frequency", Name = band.Name, Description = band.Description,
                MinFrequency = band.Min, MaxFrequency = band.Max, SortOrder = ++deckOrder,
            };
            _data.VocabularyDecks.Add(deck);
            var order = 0;
            foreach (var e in _data.VocabularyEntries.Where(e => e.Frequency >= band.Min && (band.Max is null || e.Frequency <= band.Max)))
            {
                _data.VocabularyDeckEntries.Add(new VocabularyDeckEntry { DeckId = deck.Id, EntryId = e.Id, SortOrder = ++order });
            }
        }

        // The generator's rule, by Strong's number as the generator counts (the USFM spells
        // some lemmas several ways under one number: δείκνυμι/δεικνύω, μάρτυς/μάρτυρος,
        // ἕνεκα/ἕνεκεν/εἵνεκεν): each number belongs to its most frequent vocabulary entry
        // (the first one on a tie); a book deck holds those entries with 25 to 49 NT
        // occurrences whose number occurs in the book, with the number's count in the book.
        var groupOf = _data.Lemmas.ToDictionary(l => l.Id, l => (l.StrongNumber, l.StrongSuffix));
        var canonical = new Dictionary<(int, short), VocabularyEntry>();
        foreach (var e in _data.VocabularyEntries.Where(e => e.LemmaId is not null))
        {
            var group = groupOf[e.LemmaId!.Value];
            if (!canonical.TryGetValue(group, out var current) || e.Frequency > current.Frequency)
            {
                canonical[group] = e;
            }
        }

        var seedDecks = new Dictionary<string, List<(VocabularyEntry Entry, int BookFrequency)>>(StringComparer.Ordinal);
        foreach (var book in _data.Books)
        {
            var deck = new VocabularyDeck
            {
                Id = $"book:{Uri.EscapeDataString(book.Name)}:rare-25-49",
                Kind = "book",
                Name = book.Name,
                Description = "25–49 NT occurrences",
                BookId = book.Id,
                MinFrequency = 25,
                MaxFrequency = 49,
                SortOrder = ++deckOrder,
            };
            _data.VocabularyDecks.Add(deck);
            var counts = (_lemmaCountsByBook.GetValueOrDefault(book.Id) ?? [])
                .GroupBy(kv => groupOf[kv.Key])
                .ToDictionary(g => g.Key, g => g.Sum(kv => kv.Value));
            var entries = counts
                .Where(kv => canonical.TryGetValue(kv.Key, out var e) && e.Frequency is >= 25 and <= 49)
                .Select(kv => (Entry: canonical[kv.Key], BookFrequency: kv.Value))
                .OrderBy(x => x.Entry.Frequency)
                .ThenBy(x => x.Entry.FoldKey, StringComparer.Ordinal)
                .ThenBy(x => x.Entry.Headword, StringComparer.Ordinal)
                .ToList();
            var order = 0;
            foreach (var (entry, bookFrequency) in entries)
            {
                _data.VocabularyDeckEntries.Add(new VocabularyDeckEntry
                {
                    DeckId = deck.Id, EntryId = entry.Id, BookFrequency = bookFrequency, SortOrder = ++order,
                });
            }

            seedDecks[book.Name] = entries;
        }

        CompareDecks(seedDecks);
    }

    private void CompareDecks(Dictionary<string, List<(VocabularyEntry Entry, int BookFrequency)>> seed)
    {
        const string cat = "deck-comparison";
        if (_in.BookRareWords is null)
        {
            _report.Add(cat, "not compared: learn-koine/src/greek_text/bookRareWords.generated.json is not under the source root");
            return;
        }

        int same = 0, onlySeed = 0, onlyGenerated = 0, freqDiff = 0, seedTotal = 0, generatedTotal = 0;
        var lines = new List<string>();
        foreach (var book in _data.Books)
        {
            var s = seed[book.Name].ToDictionary(x => x.Entry.Headword, x => x.BookFrequency, StringComparer.Ordinal);
            var g = (_in.BookRareWords.GetValueOrDefault(book.Name) ?? [])
                .ToDictionary(kv => GreekText.Normalize(kv.Key), kv => kv.Value, StringComparer.Ordinal);
            seedTotal += s.Count;
            generatedTotal += g.Count;
            var added = s.Keys.Where(k => !g.ContainsKey(k)).Order(StringComparer.Ordinal).ToList();
            var removed = g.Keys.Where(k => !s.ContainsKey(k)).Order(StringComparer.Ordinal).ToList();
            var changed = s.Keys.Where(k => g.TryGetValue(k, out var gf) && gf != s[k]).Order(StringComparer.Ordinal).ToList();
            same += s.Count - added.Count - changed.Count;
            onlySeed += added.Count;
            onlyGenerated += removed.Count;
            freqDiff += changed.Count;
            if (added.Count + removed.Count + changed.Count > 0)
            {
                lines.Add($"{book.Name}: seed {s.Count}, generated {g.Count}"
                    + (added.Count > 0 ? $"; only in seed: {string.Join(", ", added)}" : "")
                    + (removed.Count > 0 ? $"; only in generated: {string.Join(", ", removed)}" : "")
                    + (changed.Count > 0 ? $"; book frequency differs: {string.Join(", ", changed.Select(k => $"{k} {g[k]}→{s[k]}"))}" : ""));
            }
        }

        _report.Add(cat, $"total: seed {seedTotal} entries, generated {generatedTotal}; identical {same}, only in seed {onlySeed}, only in generated {onlyGenerated}, same word with a different book frequency {freqDiff}");
        foreach (var line in lines)
        {
            _report.Add(cat, line);
        }
    }

    // ---- step 10: word lists -------------------------------------------------------------

    private static readonly Dictionary<string, (string Name, string Description, string Purpose)> ListInfo = new()
    {
        ["articles"] = ("Articles", "Forms of the definite article with every case, number and gender each can have", "reference"),
        ["pronouns"] = ("Pronouns", "Pronoun forms with their parsing and gloss", "reference"),
        ["prepositions"] = ("Prepositions", "Prepositions with the gloss used by the preposition quiz", "quiz-gloss"),
        ["conjunctions"] = ("Conjunctions", "Conjunctions with the gloss used by the conjunction quiz", "quiz-gloss"),
        ["adverbs"] = ("Adverbs", "Adverb forms with their parsing and gloss", "reference"),
        ["interjections"] = ("Interjections", "Interjections with their parsing and gloss", "reference"),
    };

    private void BuildWordLists()
    {
        foreach (var list in _in.WordLists.Lists)
        {
            if (!ListInfo.TryGetValue(list.Id, out var info))
            {
                throw new InvalidDataException($"Unknown word list '{list.Id}'.");
            }

            _data.WordLists.Add(new WordList { Id = list.Id, Name = info.Name, Description = info.Description, Purpose = info.Purpose });
            // One item per match key (unique index). Of capitalised duplicates keep the item
            // whose form is already lower case (what a token in the text looks up), else the first.
            var chosen = list.Items
                .GroupBy(i => GreekText.MatchKey(GreekText.Normalize(i.Form)))
                .Select(g => g.OrderBy(i => GreekText.Normalize(i.Form) == g.Key ? 0 : 1).ThenBy(i => i.SortOrder).First())
                .ToHashSet();
            foreach (var item in list.Items.OrderBy(i => i.SortOrder))
            {
                var text = GreekText.Normalize(item.Form);
                var matchKey = GreekText.MatchKey(text);
                if (!chosen.Contains(item))
                {
                    var kept = chosen.First(c => GreekText.MatchKey(GreekText.Normalize(c.Form)) == matchKey);
                    var same = JsonElement.DeepEquals(kept.Value, item.Value);
                    _report.Add("word-list-duplicate-skipped",
                        $"{list.Id}: {text} → kept {GreekText.Normalize(kept.Form)}{(same ? " (same value)" : $" (values differ: skipped {item.Value.GetRawText()}, kept {kept.Value.GetRawText()})")}");
                    continue;
                }

                string? gloss = null;
                int? parsingId = null;
                string? data = null;
                var v = item.Value;
                switch (list.Id)
                {
                    case "articles":
                    {
                        var cases = v.GetProperty("case").EnumerateArray().Select(x => x.GetString()!).ToList();
                        var numbers = v.GetProperty("number").ValueKind == JsonValueKind.Array
                            ? v.GetProperty("number").EnumerateArray().Select(x => x.GetString()!).ToList()
                            : [v.GetProperty("number").GetString()!];
                        var genders = v.GetProperty("gender").EnumerateArray().Select(x => x.GetString()!).ToList();
                        if (numbers.Count != 1)
                        {
                            throw new InvalidDataException($"Article {text} has {numbers.Count} numbers; a parsing holds one.");
                        }

                        parsingId = ParsingId(new ParsingSpec
                        {
                            PartOfSpeech = "article",
                            Cases = RobinsonCode.Canonical(cases, RobinsonCode.CaseOrder),
                            Number = numbers[0],
                            Genders = RobinsonCode.Canonical(genders, RobinsonCode.GenderOrder),
                        });
                        data = JsonSerializer.Serialize(new { @case = cases, number = v.GetProperty("number"), gender = genders },
                            new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
                        break;
                    }
                    case "prepositions" or "conjunctions":
                        gloss = v.GetString()!.Trim();
                        break;
                    default:
                    {
                        gloss = v.TryGetProperty("gloss", out var g) ? g.GetString()?.Trim() : null;
                        var parse = v.GetProperty("parse").GetString()!;
                        var code = parse.Split(LearnGreekAPI.Content.Legacy.LegacyParse.Separator)[0];
                        parsingId = ParsingId(DecodeListCode(code, parse, list.Id, text));
                        if (v.TryGetProperty("GN", out var gn))
                        {
                            data = JsonSerializer.Serialize(new Dictionary<string, string?> { ["GN"] = gn.GetString() });
                        }

                        break;
                    }
                }

                _data.WordListItems.Add(new WordListItem
                {
                    Id = _data.WordListItems.Count + 1,
                    WordListId = list.Id,
                    Text = text,
                    MatchKey = matchKey,
                    Gloss = gloss,
                    ParsingId = parsingId,
                    Data = data,
                    SortOrder = item.SortOrder,
                });
            }
        }
    }

    private ParsingSpec DecodeListCode(string code, string parse, string listId, string text)
    {
        var spec = RobinsonCode.Decode(code);
        var label = parse.Split(LearnGreekAPI.Content.Legacy.LegacyParse.Separator).ElementAtOrDefault(1)?.Split(", ")[0].Trim();
        if (spec.PartOfSpeech == "pronoun" && label is not null && PronounLabels.TryGetValue(label, out var described) && described != spec.Subtype)
        {
            _report.Add("lexicon-code-description-disagree", $"{listId} list {text}: {parse} → {described}");
            spec = spec with
            {
                Subtype = described,
                PossessorNumber = described == "possessive" ? spec.PossessorNumber ?? "singular" : null,
                Person = described is "personal" or "reflexive" or "possessive" ? spec.Person : null,
            };
        }

        return spec;
    }

    /// <summary>Tokens the API must match against a word list (content-api.md 5.5 and 5.6).</summary>
    private void CheckListCoverage()
    {
        var listKeys = _data.WordListItems.GroupBy(i => i.WordListId)
            .ToDictionary(g => g.Key, g => g.Select(i => i.MatchKey).ToHashSet(StringComparer.Ordinal));
        var formById = _data.WordForms.ToDictionary(f => f.Id);
        var specById = _parsings.Values.ToDictionary(p => p.Id, p => p.Spec);
        var misses = new Dictionary<(string Category, string Key), int>();
        var tokenKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var token in _data.Tokens)
        {
            var form = formById[token.WordFormId];
            tokenKeys.Add(form.MatchKey);
            var (list, category) = specById[form.ParsingId].PartOfSpeech switch
            {
                "article" => ("articles", "article-token-no-list-item"),
                "preposition" => ("prepositions", "preposition-token-no-list-item"),
                "conjunction" => ("conjunctions", "conjunction-token-no-list-item"),
                _ => (null, null),
            };
            if (list is not null && !listKeys[list].Contains(form.MatchKey))
            {
                misses[(category!, form.MatchKey)] = misses.GetValueOrDefault((category!, form.MatchKey)) + 1;
            }
        }

        foreach (var ((category, key), count) in misses.OrderBy(m => m.Key.Category, StringComparer.Ordinal).ThenByDescending(m => m.Value).ThenBy(m => m.Key.Key, StringComparer.Ordinal))
        {
            _report.Add(category, $"{key} ({count} tokens)");
            _report.Count(category + "-tokens", count);
        }

        foreach (var item in _data.WordListItems.Where(i => !tokenKeys.Contains(i.MatchKey)))
        {
            _report.Add("word-list-not-in-text", $"{item.WordListId}: {item.Text}");
        }
    }

    // ---- step 11: paradigms --------------------------------------------------------------

    private void BuildParadigms()
    {
        foreach (var p in _in.Paradigms.Paradigms.OrderBy(p => p.SortOrder))
        {
            _data.Paradigms.Add(new Paradigm
            {
                Id = p.Id,
                Name = p.Name,
                Kind = p.Kind,
                Tense = p.Tense,
                Voice = p.Voice,
                Mood = p.Mood,
                IsSecondForm = p.IsSecondForm,
                // content-seed/README.md: λύω, except the two second-aorist tables (ἔλαβον).
                ExampleLemma = p.Id.StartsWith("second-aorist-", StringComparison.Ordinal) ? "λαμβάνω" : "λύω",
                RowAxis = p.RowAxis,
                ColumnAxis = p.ColumnAxis,
                SortOrder = p.SortOrder,
            });
            foreach (var c in p.Cells)
            {
                var segments = c.Segments.Select(s => new { type = s.Type, text = GreekText.Normalize(s.Text) }).ToList();
                _data.ParadigmCells.Add(new ParadigmCell
                {
                    ParadigmId = p.Id,
                    RowKey = c.RowKey,
                    ColumnKey = c.ColumnKey,
                    Form = GreekText.Normalize(c.Form),
                    Segments = JsonSerializer.Serialize(segments, new JsonSerializerOptions
                    {
                        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                    }),
                });
            }
        }
    }

    // ---- step 3 output -------------------------------------------------------------------

    private void FinishParsings()
    {
        foreach (var (code, (id, spec)) in _parsings.OrderBy(p => p.Value.Id))
        {
            var entity = spec.ToEntity();
            entity.Id = id;
            entity.Description = LearnGreekAPI.Content.Legacy.LegacyParse.Describe(entity);
            _data.Parsings.Add(entity);
        }
    }
}
