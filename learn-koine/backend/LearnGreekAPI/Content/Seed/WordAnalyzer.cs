using System.Globalization;

namespace LearnGreekAPI.Content.Seed;

/// <summary>One <c>wordUsages</c> entry, decoded once.</summary>
public sealed record LexiconEntry(
    int Index,
    string Form,
    string MatchKey,
    string Code,
    ParsingSpec Spec,
    int? StrongNumber,
    string? Gloss)
{
    public string? Description { get; init; }
}

/// <summary>Part of speech and the lexical classification the lexicon contributes (6.3 step 3).</summary>
public sealed record Classification(
    string PartOfSpeech,
    string? Subtype,
    bool IsDeponent = false,
    bool IsSecondForm = false,
    string? Tense = null,
    bool SharedMiddlePassive = false,
    short? PossessorPerson = null,
    string? PossessorNumber = null)
{
    public static Classification From(ParsingSpec s) => new(
        s.PartOfSpeech,
        s.Subtype,
        s.IsDeponent,
        s.IsSecondForm,
        s.Tense,
        s.Voice == "middle-passive",
        s.Subtype == "possessive" ? s.Person : null,
        s.PossessorNumber);

    /// <summary>The part that is a property of the word rather than of one form, for lemma-level votes.</summary>
    public string LemmaKey => PartOfSpeech + "/" + Subtype;
}

public enum AnalysisOutcome
{
    /// <summary>The entry's Strong's number agrees with the USFM word.</summary>
    StrongMatch,

    /// <summary>Strong's numbers differ, the parts of speech are compatible.</summary>
    CompatibleMatch,

    /// <summary>6.3 step 3 "otherwise": classification derived from the USFM and the lemma.</summary>
    Fallback,
}

public sealed record Analysis(ParsingSpec Spec, LexiconEntry? Entry, AnalysisOutcome Outcome, string? FallbackReason = null, string? FallbackSource = null)
{
    /// <summary>Set when the lexicon said deponent but the USFM voice is active, so the flag was dropped.</summary>
    public bool DroppedDeponent { get; init; }
}

/// <summary>
/// The per-word rules of content-schema.md section 6.3: inflection from the USFM
/// <c>x-morph</c>, classification (part of speech, subtype, deponent, "2nd" form) from the
/// matching lexicon entry, or derived from the USFM part of speech and the lemma.
/// </summary>
public sealed class WordAnalyzer
{
    private readonly Dictionary<string, List<LexiconEntry>> _byMatchKey;

    public WordAnalyzer(IEnumerable<LexiconEntry> entries)
    {
        _byMatchKey = entries
            .GroupBy(e => e.MatchKey, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.OrderBy(e => e.Index).ToList(), StringComparer.Ordinal);
    }

    public bool HasEntriesFor(string matchKey) => _byMatchKey.ContainsKey(matchKey);

    /// <summary>
    /// 6.3 step 2: the entry the current app would pick for this spelling (exact form, then
    /// lower case, then with or without <c>ʼ</c>) first, then every other entry for the same
    /// lower-cased spelling, in source order.
    /// </summary>
    public IReadOnlyList<LexiconEntry> Candidates(string text)
    {
        var nfc = GreekText.Normalize(text);
        var key = GreekText.MatchKey(nfc);
        var list = new List<LexiconEntry>();
        if (_byMatchKey.TryGetValue(key, out var exact))
        {
            list.AddRange(exact);
        }

        var alternative = key.EndsWith(GreekText.ElisionMark) ? key[..^1] : key + GreekText.ElisionMark;
        if (_byMatchKey.TryGetValue(alternative, out var other))
        {
            list.AddRange(other);
        }

        var primary = list.FindIndex(e => e.Form == nfc);
        if (primary > 0)
        {
            var p = list[primary];
            list.RemoveAt(primary);
            list.Insert(0, p);
        }

        return list;
    }

    /// <summary>
    /// Steps 2 to 4 for one word. Returns null when the word falls to the "otherwise" branch;
    /// the caller then calls <see cref="Fallback"/> once lemma-level votes are known.
    /// </summary>
    public Analysis? Analyze(UsfmWord word, SrMorph morph, out string? fallbackReason)
    {
        var candidates = Candidates(word.Text);
        if (candidates.Count == 0)
        {
            fallbackReason = "no-lexicon-entry";
            return null;
        }

        var best = Pick(candidates, word, morph, strong: true) ?? Pick(candidates, word, morph, strong: false);
        if (best is not null)
        {
            fallbackReason = null;
            return best;
        }

        fallbackReason = candidates.Any(c => c.StrongNumber == word.StrongNumber)
            ? "same-strong-entry-needs-inflection-usfm-lacks"
            : candidates.Any(c => Compatible(morph.PartOfSpeech, c.Spec.PartOfSpeech))
                ? "compatible-entry-needs-inflection-usfm-lacks"
                : "part-of-speech-mismatch";
        return null;
    }

    private Analysis? Pick(IReadOnlyList<LexiconEntry> candidates, UsfmWord word, SrMorph morph, bool strong)
    {
        Analysis? best = null;
        var bestScore = int.MinValue;
        for (var i = 0; i < candidates.Count; i++)
        {
            var entry = candidates[i];
            var agrees = entry.StrongNumber == word.StrongNumber;
            if (strong != agrees)
            {
                continue;
            }

            if (!strong && !Compatible(morph.PartOfSpeech, entry.Spec.PartOfSpeech))
            {
                continue;
            }

            var spec = Build(Classification.From(entry.Spec), morph, word.Lemma, out var dropped);
            if (spec is null)
            {
                continue;
            }

            // Prefer the entry whose own (per-spelling) parsing agrees most with the word here,
            // then the entry the app would use, then source order.
            var score = Agreement(entry.Spec, morph) * 4 + (i == 0 ? 1 : 0);
            if (score > bestScore)
            {
                bestScore = score;
                best = new Analysis(spec, entry, strong ? AnalysisOutcome.StrongMatch : AnalysisOutcome.CompatibleMatch)
                {
                    DroppedDeponent = dropped,
                };
            }
        }

        return best;
    }

    /// <summary>
    /// The "otherwise" branch: classification from, in order, the most common classification
    /// of the lemma's other words in the text (votes collected by the caller), a fixed table of
    /// pronoun and article lemmas, and the USFM part of speech.
    /// </summary>
    public static Analysis Fallback(UsfmWord word, SrMorph morph, string reason, Classification? lemmaVote)
    {
        string source;
        Classification? cls = null;
        if (lemmaVote is not null && Compatible(morph.PartOfSpeech, lemmaVote.PartOfSpeech))
        {
            cls = lemmaVote;
            source = "lemma";
        }
        else
        {
            cls = TableClassification(word.Lemma, morph);
            source = cls is null ? "usfm" : "table";
            cls ??= UsfmClassification(morph);
        }

        var spec = Build(cls, morph, word.Lemma, out var dropped);
        if (spec is null && source != "usfm")
        {
            cls = UsfmClassification(morph);
            source = "usfm";
            spec = Build(cls, morph, word.Lemma, out dropped);
        }

        if (spec is null)
        {
            throw new InvalidDataException(
                $"Cannot build a parsing for '{word.Text}' (lemma {word.Lemma}, {word.Morph}, line {word.LineNumber}).");
        }

        return new Analysis(spec, null, AnalysisOutcome.Fallback, reason, source) { DroppedDeponent = dropped };
    }

    /// <summary>Which lexicon parts of speech may classify a USFM part of speech when Strong's numbers differ.</summary>
    public static bool Compatible(char usfmPartOfSpeech, string lexiconPartOfSpeech) => usfmPartOfSpeech switch
    {
        'N' or 'A' or 'S' or 'E' or 'R' => lexiconPartOfSpeech is "noun" or "adjective" or "article" or "pronoun" or "indeclinable",
        'V' => lexiconPartOfSpeech is "verb",
        'P' or 'C' or 'D' or 'T' => lexiconPartOfSpeech is "adverb" or "conjunction" or "preposition" or "particle" or "interjection" or "indeclinable",
        'I' => lexiconPartOfSpeech is "interjection" or "adverb" or "particle" or "verb" or "indeclinable",
        _ => false,
    };

    /// <summary>
    /// Step 4: the parsing is the classification plus the USFM inflection that applies to its
    /// part of speech. Returns null when the USFM word lacks the inflection the part of speech
    /// needs (a noun without a case, a verb without a mood).
    /// </summary>
    public static ParsingSpec? Build(Classification cls, SrMorph m, string lemma, out bool droppedDeponent)
    {
        droppedDeponent = false;
        IReadOnlyList<string>? One(string? v) => v is null ? null : [v];

        switch (cls.PartOfSpeech)
        {
            case "noun":
            case "adjective":
            case "article":
                if (m.Case is null || m.Number is null)
                {
                    return null;
                }

                return new ParsingSpec
                {
                    PartOfSpeech = cls.PartOfSpeech,
                    Subtype = cls.PartOfSpeech == "article" ? null : cls.Subtype,
                    Cases = One(m.Case),
                    Number = m.Number,
                    Genders = One(m.Gender),
                };
            case "pronoun":
            {
                if (m.Case is null || m.Number is null)
                {
                    return null;
                }

                var subtype = cls.Subtype ?? "personal";
                short? person = null;
                string? possessorNumber = null;
                var genders = One(m.Gender);
                switch (subtype)
                {
                    case "personal":
                        // Robinson writes person only for the first and second person (P-1GS);
                        // αὐτός is P-GSM, with gender.
                        person = m.Person is 1 or 2 ? m.Person : null;
                        if (person is not null)
                        {
                            genders = null;
                        }
                        break;
                    case "reflexive":
                        person = m.Person ?? 3;
                        break;
                    case "possessive":
                        var table = PossessiveTable.GetValueOrDefault(GreekText.Normalize(lemma));
                        person = table.Person ?? cls.PossessorPerson ?? m.Person;
                        possessorNumber = table.Number ?? cls.PossessorNumber;
                        if (person is null || possessorNumber is null)
                        {
                            return null;
                        }
                        break;
                }

                return new ParsingSpec
                {
                    PartOfSpeech = "pronoun",
                    Subtype = subtype,
                    Person = person,
                    PossessorNumber = possessorNumber,
                    Cases = One(m.Case),
                    Number = m.Number,
                    Genders = genders,
                };
            }
            case "verb":
            {
                if (!m.HasVerbInflection)
                {
                    return null;
                }

                var voice = m.Voice!;
                if (cls.SharedMiddlePassive && voice is "middle" or "passive"
                    && m.Tense is "present" or "imperfect" or "perfect" or "pluperfect")
                {
                    // The lexicon says the form is shared by middle and passive; the USFM picks one.
                    voice = "middle-passive";
                }

                var deponent = cls.IsDeponent;
                if (deponent && voice == "active")
                {
                    deponent = false;
                    droppedDeponent = true;
                }

                var spec = new ParsingSpec
                {
                    PartOfSpeech = "verb",
                    Tense = m.Tense,
                    IsSecondForm = cls.IsSecondForm && cls.Tense == m.Tense,
                    Voice = voice,
                    IsDeponent = deponent,
                    Mood = m.Mood,
                };
                if (m.Mood == "participle")
                {
                    if (m.Case is null || m.Number is null)
                    {
                        return null;
                    }

                    return spec with { Cases = One(m.Case), Number = m.Number, Genders = One(m.Gender) };
                }

                if (m.Mood == "infinitive")
                {
                    return spec;
                }

                if (m.Person is null || m.Number is null)
                {
                    return null;
                }

                return spec with { Person = m.Person, Number = m.Number };
            }
            case "adverb" or "conjunction" or "preposition" or "interjection":
                return new ParsingSpec { PartOfSpeech = cls.PartOfSpeech };
            case "particle":
                return new ParsingSpec { PartOfSpeech = "particle", Subtype = cls.Subtype is "negative" or "interrogative" ? cls.Subtype : null };
            case "indeclinable":
                return new ParsingSpec { PartOfSpeech = "indeclinable", Subtype = cls.Subtype ?? "hebrew" };
            default:
                return null;
        }
    }

    /// <summary>How many inflection slots of a lexicon parsing agree with the USFM word.</summary>
    private static int Agreement(ParsingSpec s, SrMorph m)
    {
        var n = 0;
        if (m.Case is not null && s.Cases?.Contains(m.Case) == true) n++;
        if (m.Number is not null && s.Number == m.Number) n++;
        if (m.Gender is not null && s.Genders?.Contains(m.Gender) == true) n++;
        if (m.Person is not null && s.Person == m.Person) n++;
        if (m.Tense is not null && s.Tense == m.Tense) n++;
        if (m.Mood is not null && s.Mood == m.Mood) n++;
        if (m.Voice is not null && s.Voice is not null && (s.Voice == m.Voice || s.Voice == "middle-passive" && m.Voice != "active")) n++;
        return n;
    }

    private static readonly Dictionary<string, (short? Person, string? Number)> PossessiveTable = new()
    {
        ["ἐμός"] = (1, "singular"),
        ["σός"] = (2, "singular"),
        ["ἡμέτερος"] = (1, "plural"),
        ["ὑμέτερος"] = (2, "plural"),
    };

    private static readonly Dictionary<string, string> PronounLemmas = BuildPronounLemmas();

    private static Dictionary<string, string> BuildPronounLemmas()
    {
        var d = new Dictionary<string, string>();
        void Add(string subtype, params string[] lemmas)
        {
            foreach (var l in lemmas)
            {
                d[GreekText.Normalize(l)] = subtype;
            }
        }

        Add("personal", "ἐγώ", "σύ", "ἡμεῖς", "ὑμεῖς", "αὐτός", "κἀγώ");
        Add("relative", "ὅς", "ὅστις", "ὅσπερ");
        Add("demonstrative", "οὗτος", "ἐκεῖνος", "ὅδε", "κἀκεῖνος");
        Add("reflexive", "ἑαυτοῦ", "σεαυτοῦ", "ἐμαυτοῦ");
        Add("reciprocal", "ἀλλήλων");
        Add("possessive", "ἐμός", "σός", "ἡμέτερος", "ὑμέτερος");
        Add("interrogative", "τίς", "ποῖος", "πόσος", "ποταπός", "πηλίκος");
        Add("indefinite", "τὶς");
        Add("correlative", "τοιοῦτος", "τοσοῦτος", "οἷος", "ὅσος", "ἡλίκος", "ὁποῖος", "τηλικοῦτος");
        return d;
    }

    private static readonly HashSet<string> NegativeParticles = ["οὐ", "οὐκ", "οὐχ", "οὐχί", "μή"];

    /// <summary>Fixed classification for the article and pronoun lemmas, when the USFM tags them E or R.</summary>
    public static Classification? TableClassification(string lemma, SrMorph m)
    {
        var l = GreekText.Normalize(lemma);
        if (m.PartOfSpeech is 'E' or 'R')
        {
            if (l == "ὁ")
            {
                return new Classification("article", null);
            }

            if (PronounLemmas.TryGetValue(l, out var subtype))
            {
                return new Classification("pronoun", subtype);
            }

            // SR uses inflected lemmas for some personal pronouns (μου, ὑμῖν, ἡμάς …).
            if (m.PartOfSpeech == 'R' && m.Person is 1 or 2)
            {
                return new Classification("pronoun", "personal");
            }
        }

        if (m.PartOfSpeech is 'T' or 'D' && NegativeParticles.Contains(l))
        {
            return new Classification("particle", "negative");
        }

        return null;
    }

    /// <summary>Classification from the USFM part of speech alone.</summary>
    public static Classification UsfmClassification(SrMorph m) => m.PartOfSpeech switch
    {
        'N' => new Classification("noun", null),
        'A' or 'S' or 'E' or 'R' => new Classification("adjective", null),
        'V' => new Classification("verb", null),
        'P' => new Classification("preposition", null),
        'C' => new Classification("conjunction", null),
        'D' => new Classification("adverb", null),
        'T' => new Classification("particle", null),
        'I' => m.HasVerbInflection ? new Classification("verb", null) : new Classification("interjection", null),
        _ => throw new ArgumentOutOfRangeException(nameof(m), m.PartOfSpeech.ToString(CultureInfo.InvariantCulture)),
    };
}
