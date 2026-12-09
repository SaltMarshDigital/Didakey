using System.Text;
using System.Text.Json;
using LearnGreekAPI.Models.Data.Content;

namespace LearnGreekAPI.Content.Legacy;

/// <summary>
/// The English parsing description in the wording the frontend grids test with
/// <c>includes(...)</c> (content-api.md sections 5.1, 5.2 and 5.4). A pure function of
/// the parsing columns. The C2 seed fills <c>Parsings.Description</c> with it, and the
/// read API builds <c>legacyParse</c> (<c>Code + "｜" + Describe(parsing)</c>) with it.
/// </summary>
public static class LegacyParse
{
    /// <summary>U+FF5C FULLWIDTH VERTICAL LINE, the separator between code and description.</summary>
    public const string Separator = "｜";

    private static readonly string[] CaseOrder = ["vocative", "nominative", "genitive", "dative", "accusative"];
    private static readonly string[] GenderOrder = ["masculine", "feminine", "neuter"];

    /// <summary><c>Code + "｜" + Describe(parsing)</c>, for every word that is not an article.</summary>
    public static string ForWord(Parsing parsing) => parsing.Code + Separator + Describe(parsing);

    /// <summary>
    /// <c>legacyParse</c> of a word in a verse (content-api.md 5.1 and 5.5): for an article, the lenient string of
    /// its <c>articles</c> list item; for every other word, and for an article with no list item,
    /// <see cref="ForWord(Parsing)"/>.
    /// </summary>
    public static string ForWord(Parsing parsing, LenientArticle? article)
        => parsing.PartOfSpeech == "article"
            ? (article ?? LenientArticle.FromParsing(parsing)).LegacyParse
            : ForWord(parsing);

    /// <summary>
    /// The description of a parsing, segments joined by <c>", "</c>, in the grammar of
    /// content-api.md section 5.2. Null columns are left out.
    /// </summary>
    /// <exception cref="ArgumentException">The columns are not a valid combination
    /// (unknown part of speech or subtype, active and deponent together).</exception>
    public static string Describe(Parsing p)
    {
        ArgumentNullException.ThrowIfNull(p);
        var segments = new List<string>(8);

        switch (p.PartOfSpeech)
        {
            case "noun":
                segments.Add("Noun");
                AddNominal(segments, p);
                AddLabel(segments, NominalLabel(p));
                break;
            case "adjective":
                segments.Add("Adjective");
                AddNominal(segments, p);
                AddLabel(segments, NominalLabel(p));
                break;
            case "article":
                segments.Add("definite article");
                AddNominal(segments, p);
                break;
            case "pronoun":
                segments.Add(PronounLabel(p.Subtype));
                AddLabel(segments, Person(p.Person));
                AddLabel(segments, Cases(p.Cases));
                AddLabel(segments, p.Number);
                AddLabel(segments, Genders(p.Genders));
                break;
            case "verb":
                segments.Add("Verb");
                AddLabel(segments, Tense(p));
                AddLabel(segments, Voice(p));
                AddLabel(segments, Mood(p.Mood));
                if (p.Mood == "participle")
                {
                    AddNominal(segments, p);
                }
                else if (p.Mood != "infinitive")
                {
                    AddLabel(segments, Person(p.Person));
                    AddLabel(segments, p.Number);
                }
                break;
            case "adverb":
                segments.Add("Adverb");
                break;
            case "conjunction":
                segments.Add("Conjunction");
                break;
            case "preposition":
                segments.Add("Preposition");
                break;
            case "interjection":
                segments.Add("Interjection");
                break;
            case "particle":
                segments.Add("Particle");
                AddLabel(segments, p.Subtype switch
                {
                    null => null,
                    "negative" => "Negative",
                    "interrogative" => "Interrogative",
                    _ => throw new ArgumentException($"Particle subtype '{p.Subtype}' has no description.", nameof(p)),
                });
                break;
            case "indeclinable":
                segments.Add(p.Subtype switch
                {
                    "hebrew" => "Hebrew transliterated word (indeclinable)",
                    "aramaic" => "Aramaic transliterated word (indeclinable)",
                    _ => throw new ArgumentException($"Indeclinable subtype '{p.Subtype}' has no description.", nameof(p)),
                });
                break;
            default:
                throw new ArgumentException($"Unknown part of speech '{p.PartOfSpeech}'.", nameof(p));
        }

        return string.Join(", ", segments);
    }

    /// <summary>
    /// <c>legacyParse</c> of an article (content-api.md section 5.5): the article word list's
    /// <c>Data</c> written as <c>greekArticles.js</c> does with <c>JSON.stringify</c> (keys
    /// <c>case</c>, <c>number</c>, <c>gender</c> in that order, no spaces), then
    /// <c>" definite article"</c>. Accepts <c>Data</c> in any key order or spacing, as
    /// PostgreSQL <c>jsonb</c> returns it.
    /// </summary>
    public static string ForArticle(string dataJson)
    {
        using var doc = JsonDocument.Parse(dataJson);
        var root = doc.RootElement;
        var sb = new StringBuilder("{");
        sb.Append("\"case\":").Append(Compact(root.GetProperty("case")));
        sb.Append(",\"number\":").Append(Compact(root.GetProperty("number")));
        sb.Append(",\"gender\":").Append(Compact(root.GetProperty("gender")));
        sb.Append("} definite article");
        return sb.ToString();
    }

    private static string Compact(JsonElement element)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions
        {
            Indented = false,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }))
        {
            element.WriteTo(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void AddNominal(List<string> segments, Parsing p)
    {
        AddLabel(segments, Cases(p.Cases));
        AddLabel(segments, p.Number);
        AddLabel(segments, Genders(p.Genders));
    }

    private static void AddLabel(List<string> segments, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            segments.Add(value);
        }
    }

    private static string? NominalLabel(Parsing p) => p.Subtype switch
    {
        null => null,
        "person" => "Person",
        "location" => "Location",
        "title" => "Title",
        "gentilic" => "Gentilic",
        "comparative" => "Comparative",
        "superlative" => "Superlative",
        "numeral" => "Numeral",
        _ => throw new ArgumentException($"Subtype '{p.Subtype}' has no {p.PartOfSpeech} label.", nameof(p)),
    };

    private static string PronounLabel(string? subtype) => subtype switch
    {
        "personal" => "Personal pronoun",
        "relative" => "Relative pronoun",
        "demonstrative" => "Demonstrative pronoun",
        "reflexive" => "Reflexive pronoun",
        "reciprocal" => "Reciprocal pronoun",
        "possessive" => "Possessive pronoun",
        "interrogative" => "Interrogative pronoun",
        "indefinite" => "Indefinite pronoun",
        "correlative" => "Correlative pronoun",
        _ => throw new ArgumentException($"Pronoun subtype '{subtype}' has no label."),
    };

    private static string? Cases(string[]? cases)
    {
        if (cases is null || cases.Length == 0)
        {
            return null;
        }

        var ordered = Ordered(cases, CaseOrder, "case");
        return string.Join(" or ", ordered.Select(c => c == "vocative" ? "Vocative" : c));
    }

    private static string? Genders(string[]? genders)
        => genders is null || genders.Length == 0 ? null : string.Join(" or ", Ordered(genders, GenderOrder, "gender"));

    private static IEnumerable<string> Ordered(string[] values, string[] order, string what)
    {
        foreach (var v in values)
        {
            if (Array.IndexOf(order, v) < 0)
            {
                throw new ArgumentException($"Unknown {what} '{v}'.");
            }
        }

        return order.Where(values.Contains);
    }

    private static string? Person(short? person) => person switch
    {
        null => null,
        1 => "first",
        2 => "second",
        3 => "third",
        _ => throw new ArgumentException($"Person {person} is out of range."),
    };

    private static string? Tense(Parsing p)
        => p.Tense is null ? null : p.IsSecondForm ? "2nd " + p.Tense : p.Tense;

    private static string? Voice(Parsing p)
    {
        if (p.Voice is null)
        {
            return null;
        }

        if (!p.IsDeponent)
        {
            return p.Voice == "middle-passive" ? "middle or passive" : p.Voice;
        }

        return p.Voice switch
        {
            "middle" => "Middle deponent",
            "passive" => "Passive deponent",
            "middle-passive" => "Middle or Passive deponent",
            _ => throw new ArgumentException($"Voice '{p.Voice}' cannot be deponent."),
        };
    }

    private static string? Mood(string? mood) => mood switch
    {
        "participle" => "Participle",
        "infinitive" => "Infinitive",
        _ => mood,
    };
}

/// <summary>
/// What an article accepts in the lenient article grid (content-api.md 5.5): every case, number and gender the
/// spelling can have, from its <c>articles</c> list item, and the matching <c>legacyParse</c> string.
/// </summary>
/// <param name="Cases">Canonical order (<see cref="ContentVocabulary.Cases"/>).</param>
/// <param name="Numbers">Canonical order.</param>
/// <param name="Genders">Canonical order.</param>
/// <param name="LegacyParse"><c>JSON.stringify(greekArticles[word]) + " definite article"</c>.</param>
/// <param name="FromList">False for the fallback built from the in-context parsing.</param>
public sealed record LenientArticle(
    IReadOnlyList<string> Cases,
    IReadOnlyList<string> Numbers,
    IReadOnlyList<string> Genders,
    string LegacyParse,
    bool FromList)
{
    /// <summary>From an <c>articles</c> list item's <c>Data</c> (any key order or spacing; <c>number</c> a string or an array).</summary>
    public static LenientArticle FromListData(string dataJson)
    {
        using var doc = JsonDocument.Parse(dataJson);
        var root = doc.RootElement;
        return new LenientArticle(
            Canonical(Strings(root.GetProperty("case")), ContentVocabulary.Cases),
            Canonical(Strings(root.GetProperty("number")), ContentVocabulary.Numbers),
            Canonical(Strings(root.GetProperty("gender")), ContentVocabulary.Genders),
            Legacy.LegacyParse.ForArticle(dataJson),
            FromList: true);
    }

    /// <summary>
    /// The fallback for an article spelling with no list item: its own in-context parsing, so it is graded strictly.
    /// <c>legacyParse</c> is then the ordinary <c>Code｜definite article, {case}, {number}, {gender}</c> (5.2), not the
    /// list's JSON form: it passes every grid check, including the vocative marker, which a lower-case
    /// <c>"vocative"</c> in the JSON form would not.
    /// </summary>
    public static LenientArticle FromParsing(Parsing parsing) => new(
        Canonical(parsing.Cases ?? [], ContentVocabulary.Cases),
        parsing.Number is null ? [] : [parsing.Number],
        Canonical(parsing.Genders ?? [], ContentVocabulary.Genders),
        Legacy.LegacyParse.ForWord(parsing),
        FromList: false);

    private static IEnumerable<string> Strings(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Array => element.EnumerateArray().Select(e => e.GetString()!).ToArray(),
        JsonValueKind.String => [element.GetString()!],
        _ => [],
    };

    private static string[] Canonical(IEnumerable<string> values, string[] order)
        => values.Distinct().OrderBy(v => Array.IndexOf(order, v) is var i and >= 0 ? i : int.MaxValue).ToArray();
}
