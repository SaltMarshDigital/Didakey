using LearnGreekAPI.Content.Legacy;
using LearnGreekAPI.Models.Data.Content;

namespace LearnGreekAPI.Tests.Content;

/// <summary>
/// The C# port of every substring test the frontend makes on a word's <c>parse</c> string (content-api.md 5.4),
/// each paired with the invariant it must satisfy for the word's parsing. Shared by the unit tests (hand-built
/// parsings) and the integration contract test (every parsing and every token in the seeded database; linked
/// into that project). The tests are copied from the real components; the file names are given per group.
/// </summary>
public static class CompatibilityChecks
{
    /// <summary><c>scoreDirectory</c> in <c>src/utils.js</c>, in its key order (F13 merged: Conjunction 4).</summary>
    public static readonly IReadOnlyList<(string Key, int Points)> ScoreDirectory =
    [
        ("Adjective", 3), ("Noun", 3), ("Relative pronoun", 3), ("Demonstrative pronoun", 3), ("Reciprocal pronoun", 3),
        ("Personal pronoun", 3), ("Correlative pronoun", 3), ("Adverb", 1), ("Particle", 1), ("definite article", 3),
        ("Conjunction", 4), ("Verb", 5), ("Participle", 5), ("Infinitive", 2), ("Preposition", 4),
    ];

    private static readonly string[] GridCases = ["nominative", "genitive", "dative", "accusative"];
    private static readonly string[] GridNumbers = ["singular", "plural"];
    private static readonly string[] GridGenders = ["masculine", "feminine", "neuter"];
    private static readonly string[] Persons = ["first", "second", "third"];
    private static readonly string[] GridTenses = ["present", "aorist", "future", "perfect", "imperfect", "pluperfect"];
    private static readonly string[] Moods = ["indicative", "subjunctive", "optative", "imperative"];

    /// <summary><c>scoreVerse</c> for one word: every key found as a substring adds its points.</summary>
    public static int Score(string parse) => ScoreDirectory.Where(k => parse.Contains(k.Key, StringComparison.Ordinal)).Sum(k => k.Points);

    /// <summary>The points a word must score (content-api.md 5.4, S1).</summary>
    public static int ExpectedScore(Parsing p) => p.PartOfSpeech switch
    {
        "noun" or "adjective" or "article" => 3,
        "pronoun" => p.Subtype is "relative" or "demonstrative" or "reciprocal" or "personal" or "correlative" ? 3 : 0,
        "adverb" or "particle" => 1,
        "conjunction" or "preposition" => 4,
        "verb" => p.Mood switch { "participle" => 10, "infinitive" => 7, _ => 5 },
        _ => 0,
    };

    /// <summary>
    /// Every check of 5.4 for one word. Returns the failures (empty when all hold).
    /// </summary>
    /// <param name="parse">The word's <c>legacyParse</c>.</param>
    /// <param name="p">The word's in-context parsing.</param>
    /// <param name="article">For an article, what it accepts (A3–A5 use these sets); null for other words.</param>
    /// <param name="description"><c>parsing.description</c>, from which the client derives <c>partOfSpeech</c> (5.3) for D1–D2.</param>
    public static List<string> Check(string parse, Parsing p, LenientArticle? article, string description)
    {
        var failures = new List<string>();
        var lower = parse.ToLowerInvariant();
        bool Has(string s) => parse.Contains(s, StringComparison.Ordinal);
        bool HasLower(string s) => lower.Contains(s, StringComparison.Ordinal);
        void Iff(string id, bool actual, bool expected)
        {
            if (actual != expected)
            {
                failures.Add($"{id}: test is {actual.ToString().ToLowerInvariant()}, parsing says {expected.ToString().ToLowerInvariant()}");
            }
        }

        var pos = p.PartOfSpeech;
        var isVerb = pos == "verb";
        var finite = isVerb && p.Mood is not ("participle" or "infinitive");
        IReadOnlyCollection<string> cases = article is not null ? article.Cases : p.Cases ?? [];
        IReadOnlyCollection<string> numbers = article is not null ? article.Numbers : p.Number is null ? [] : [p.Number];
        IReadOnlyCollection<string> genders = article is not null ? article.Genders : p.Genders ?? [];

        // Word.jsx handleModeSelect
        Iff("W1 Interjection", Has("Interjection"), pos == "interjection");
        Iff("W2 Hebrew", Has("Hebrew transliterated word (indeclinable)"), pos == "indeclinable" && p.Subtype == "hebrew");
        Iff("W3 Noun and Adjective", Has("Noun") || Has("Adjective"), pos is "noun" or "adjective");
        Iff("W4 pronoun", Has("pronoun"), pos == "pronoun");
        Iff("W5 definite article", Has("definite article"), pos == "article");
        Iff("W5/G2 Conjunction", Has("Conjunction"), pos == "conjunction");
        Iff("W5/G1 Preposition", Has("Preposition"), pos == "preposition");
        Iff("W5 Verb", Has("Verb"), isVerb);
        Iff("W5/G4 Particle", Has("Particle"), pos == "particle");
        Iff("W5/G3 Adverb", Has("Adverb"), pos == "adverb");

        // utils.js scoreVerse
        Iff($"S1 score {Score(parse)} = {ExpectedScore(p)}", Score(parse) == ExpectedScore(p), true);

        // ArticleGrid.jsx (and VerbGrid.jsx V8: the same vocative marker)
        Iff("A1 vocative marker", Has("Vocative") && !Has("nominative"), cases.Count == 1 && cases.Contains("vocative"));
        Iff("A2 person labels", Persons.Any(Has), p.Person is not null);
        foreach (var c in GridCases)
        {
            Iff($"A3 {c}", Has(c), cases.Contains(c));
        }

        foreach (var n in GridNumbers)
        {
            Iff($"A4 {n}", Has(n), numbers.Contains(n));
        }

        foreach (var g in GridGenders)
        {
            Iff($"A5 {g}", Has(g), genders.Contains(g));
        }

        // PronounGrid.jsx
        Iff("P2 Reflexive", Has("Reflexive"), pos == "pronoun" && p.Subtype == "reflexive");
        Iff("P2 Possessive", Has("Possessive"), pos == "pronoun" && p.Subtype == "possessive");
        Iff("P2 Personal", Has("Personal"), pos == "pronoun" && p.Subtype == "personal");
        for (var i = 0; i < Persons.Length; i++)
        {
            Iff($"P3 {Persons[i]}", Has(Persons[i]), p.Person == i + 1);
        }

        // VerbGrid.jsx
        Iff("V1 finite", !Has("Participle") && !Has("Infinitive") && Has("Verb"), finite);
        Iff("V1 Participle", Has("Participle"), isVerb && p.Mood == "participle");
        Iff("V1 Infinitive", Has("Infinitive"), isVerb && p.Mood == "infinitive");
        foreach (var t in GridTenses)
        {
            Iff($"V2 {t}", Has(t), p.Tense == t || (t == "perfect" && p.Tense is "imperfect" or "pluperfect"));
        }

        Iff("V3 imperfect", Has("imperfect"), p.Tense == "imperfect");
        Iff("V3 2nd aorist", Has("2nd aorist"), p.Tense == "aorist" && p.IsSecondForm);
        foreach (var (t, matches) in new[] { ("imperfect", p.Tense == "imperfect"), ("2nd aorist", p.Tense == "aorist" && p.IsSecondForm) })
        {
            var activeIndicative = matches && p.Voice == "active" && !p.IsDeponent && p.Mood == "indicative";
            Iff($"V4 {t} 1s", Has($"{t}, active, indicative, first, singular"), activeIndicative && p.Person == 1 && p.Number == "singular");
            Iff($"V4 {t} 3p", Has($"{t}, active, indicative, third, plural"), activeIndicative && p.Person == 3 && p.Number == "plural");
        }

        Iff("V5 deponent", HasLower("deponent"), p.IsDeponent);
        Iff("V5 middle", HasLower("middle"), p.Voice is "middle" or "middle-passive");
        Iff("V5 passive", HasLower("passive"), p.Voice is "passive" or "middle-passive");
        Iff("V5 active", HasLower("active"), p.Voice == "active");
        foreach (var m in Moods)
        {
            Iff($"V6 {m}", Has(m), p.Mood == m);
        }

        // CheckWord.jsx, on partOfSpeech = parsing.description.split(", ")[0] (5.3)
        var partOfSpeech = description.Split(", ")[0];
        foreach (var (word, expected) in new[]
                 {
                     ("Noun", pos == "noun"), ("Adjective", pos == "adjective"), ("Verb", isVerb),
                     ("Adverb", pos == "adverb"), ("Particle", pos == "particle"), ("Interjection", pos == "interjection"),
                 })
        {
            Iff($"D1 {word}", partOfSpeech.Contains(word, StringComparison.Ordinal), expected);
        }

        Iff("D2 Hebrew", partOfSpeech.Contains("Hebrew", StringComparison.Ordinal), pos == "indeclinable" && p.Subtype == "hebrew");
        Iff("D2 Aramaic", partOfSpeech.Contains("Aramaic", StringComparison.Ordinal), pos == "indeclinable" && p.Subtype == "aramaic");

        // Words to avoid (5.4): nothing else may carry a grid word.
        Iff("avoid Vocative", Has("Vocative"), cases.Contains("vocative"));

        return failures;
    }
}
