using System.Text;
using LearnGreekAPI.Content.Legacy;
using LearnGreekAPI.Models.Data.Content;

namespace LearnGreekAPI.Content.Seed;

/// <summary>
/// The columns of one <see cref="Parsing"/>, plus the possessor number of a possessive
/// pronoun (kept only in the code, content-api.md change 13). Two specs are the same
/// parsing exactly when their <see cref="Code"/> is equal: the code is generated from the
/// columns and is injective.
/// </summary>
public sealed record ParsingSpec
{
    public required string PartOfSpeech { get; init; }
    public string? Subtype { get; init; }
    public string? Tense { get; init; }
    public bool IsSecondForm { get; init; }
    public string? Voice { get; init; }
    public bool IsDeponent { get; init; }
    public string? Mood { get; init; }
    public short? Person { get; init; }

    /// <summary>Canonical order (vocative, nominative, genitive, dative, accusative).</summary>
    public IReadOnlyList<string>? Cases { get; init; }
    public string? Number { get; init; }

    /// <summary>Canonical order (masculine, feminine, neuter).</summary>
    public IReadOnlyList<string>? Genders { get; init; }

    /// <summary>Possessive pronouns only: <c>singular</c> or <c>plural</c> (ἐμός vs ἡμέτερος).</summary>
    public string? PossessorNumber { get; init; }

    public string Code => RobinsonCode.Encode(this);

    public Parsing ToEntity() => new()
    {
        Code = Code,
        PartOfSpeech = PartOfSpeech,
        Subtype = Subtype,
        Tense = Tense,
        IsSecondForm = IsSecondForm,
        Voice = Voice,
        IsDeponent = IsDeponent,
        Mood = Mood,
        Person = Person,
        Cases = Cases?.ToArray(),
        Number = Number,
        Genders = Genders?.ToArray(),
        Description = string.Empty,
    };

    public string Describe()
    {
        var entity = ToEntity();
        return LegacyParse.Describe(entity);
    }
}

/// <summary>Robinson-style parsing codes, as the bundled lexicon uses (<c>V-2AAI-3S</c>, <c>N-GSM-P</c>).</summary>
public static class RobinsonCode
{
    internal static readonly string[] CaseOrder = ["vocative", "nominative", "genitive", "dative", "accusative"];
    internal static readonly string[] GenderOrder = ["masculine", "feminine", "neuter"];

    private static readonly Dictionary<char, string> CaseLetters = new()
    {
        ['N'] = "nominative", ['G'] = "genitive", ['D'] = "dative", ['A'] = "accusative", ['V'] = "vocative",
    };

    private static readonly Dictionary<char, string> GenderLetters = new()
    {
        ['M'] = "masculine", ['F'] = "feminine", ['N'] = "neuter",
    };

    private static readonly Dictionary<char, string> TenseLetters = new()
    {
        ['P'] = "present", ['I'] = "imperfect", ['F'] = "future", ['A'] = "aorist", ['R'] = "perfect", ['L'] = "pluperfect",
    };

    private static readonly Dictionary<char, string> MoodLetters = new()
    {
        ['I'] = "indicative", ['S'] = "subjunctive", ['O'] = "optative", ['M'] = "imperative", ['N'] = "infinitive", ['P'] = "participle",
    };

    private static readonly Dictionary<char, (string Voice, bool Deponent)> VoiceLetters = new()
    {
        ['A'] = ("active", false), ['M'] = ("middle", false), ['P'] = ("passive", false), ['E'] = ("middle-passive", false),
        ['D'] = ("middle", true), ['O'] = ("passive", true), ['N'] = ("middle-passive", true),
    };

    private static readonly Dictionary<char, string> PronounHeads = new()
    {
        ['P'] = "personal", ['R'] = "relative", ['D'] = "demonstrative", ['F'] = "reflexive", ['C'] = "reciprocal",
        ['S'] = "possessive", ['I'] = "interrogative", ['X'] = "indefinite", ['K'] = "correlative",
        // "Correlative or interrogative pronoun" (πόσος, ποῖος): one subtype only; interrogative
        // keeps today's verse score (the old description never contained "Correlative pronoun").
        ['Q'] = "interrogative",
    };

    private static readonly Dictionary<string, string> NominalSubtypes = new()
    {
        ["P"] = "person", ["L"] = "location", ["T"] = "title", ["LG"] = "gentilic", ["PG"] = "gentilic",
        ["C"] = "comparative", ["S"] = "superlative", ["NUI"] = "numeral",
    };

    /// <summary>
    /// Decodes a code of the bundled lexicon into columns. Lossy on purpose where the schema
    /// has no column: <c>-K</c> (crasis with καί), <c>ADV-C/-I/-K/-N</c>, <c>CONJ-N</c>,
    /// <c>HEB-T</c> and the person/location distinction of gentilics are dropped.
    /// The legacy case letter <c>V</c> means "Vocative or nominative" (as its description
    /// says), so it decodes to both cases.
    /// </summary>
    /// <exception cref="FormatException">The code is not one this decoder knows.</exception>
    public static ParsingSpec Decode(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        var parts = code.Trim().Split('-');
        var head = parts[0];
        try
        {
            switch (head)
            {
                case "ADV" when parts.Length == 1 || parts is [_, "C" or "I" or "K" or "N"]:
                    return new ParsingSpec { PartOfSpeech = "adverb" };
                case "CONJ" when parts.Length == 1 || parts is [_, "N"]:
                    return new ParsingSpec { PartOfSpeech = "conjunction" };
                case "PREP" when parts.Length == 1:
                    return new ParsingSpec { PartOfSpeech = "preposition" };
                case "INJ" when parts.Length == 1:
                    return new ParsingSpec { PartOfSpeech = "interjection" };
                case "PRT" when parts.Length == 1:
                    return new ParsingSpec { PartOfSpeech = "particle" };
                case "PRT" when parts is [_, "N"]:
                    return new ParsingSpec { PartOfSpeech = "particle", Subtype = "negative" };
                case "PRT" when parts is [_, "I"]:
                    return new ParsingSpec { PartOfSpeech = "particle", Subtype = "interrogative" };
                case "HEB" when parts.Length == 1 || parts is [_, "T"]:
                    return new ParsingSpec { PartOfSpeech = "indeclinable", Subtype = "hebrew" };
                case "ARAM" when parts.Length == 1:
                    return new ParsingSpec { PartOfSpeech = "indeclinable", Subtype = "aramaic" };
                case "A" when parts is [_, "NUI"]:
                    // Indeclinable numeral (δύο, δώδεκα): no case, number or gender in the lexicon.
                    return new ParsingSpec { PartOfSpeech = "adjective", Subtype = "numeral" };
                case "N" or "A" when parts.Length is 2 or 3:
                {
                    var (cases, number, genders) = Nominal(parts[1]);
                    string? subtype = null;
                    if (parts.Length == 3 && !NominalSubtypes.TryGetValue(parts[2], out subtype))
                    {
                        throw new FormatException($"unknown subtype '{parts[2]}'");
                    }

                    return new ParsingSpec
                    {
                        PartOfSpeech = head == "N" ? "noun" : "adjective",
                        Subtype = subtype,
                        Cases = cases,
                        Number = number,
                        Genders = genders,
                    };
                }
                case "T" when parts.Length == 2:
                {
                    var (cases, number, genders) = Nominal(parts[1]);
                    return new ParsingSpec { PartOfSpeech = "article", Cases = cases, Number = number, Genders = genders };
                }
                case "V" when parts.Length is 2 or 3:
                    return Verb(parts);
                case { Length: 1 } when PronounHeads.TryGetValue(head[0], out var subtype) && parts.Length is 2 or 3:
                    return Pronoun(head[0], subtype, parts);
                default:
                    throw new FormatException("unknown shape");
            }
        }
        catch (Exception ex) when (ex is FormatException or KeyNotFoundException or IndexOutOfRangeException)
        {
            throw new FormatException($"Cannot decode parsing code '{code}': {ex.Message}", ex);
        }
    }

    private static ParsingSpec Pronoun(char head, string subtype, string[] parts)
    {
        if (parts.Length == 3 && !(head == 'P' && parts[2] == "K"))
        {
            throw new FormatException($"unknown pronoun suffix '{parts[2]}'");
        }

        var body = parts[1];
        short? person = null;
        string? possessorNumber = null;
        if (body.Length > 0 && char.IsDigit(body[0]))
        {
            person = (short)(body[0] - '0');
            body = body[1..];
        }

        if (head == 'S')
        {
            possessorNumber = NumberLetter(body[0]);
            body = body[1..];
        }

        var (cases, number, genders) = Nominal(body, gendersOptional: true);
        return new ParsingSpec
        {
            PartOfSpeech = "pronoun",
            Subtype = subtype,
            Person = person,
            PossessorNumber = possessorNumber,
            Cases = cases,
            Number = number,
            Genders = genders,
        };
    }

    private static ParsingSpec Verb(string[] parts)
    {
        var tvm = parts[1];
        var second = tvm.StartsWith('2');
        if (second)
        {
            tvm = tvm[1..];
        }

        if (tvm.Length != 3)
        {
            throw new FormatException("tense-voice-mood must be 3 letters");
        }

        var tense = TenseLetters[tvm[0]];
        var (voice, deponent) = VoiceLetters[tvm[1]];
        var mood = MoodLetters[tvm[2]];
        short? person = null;
        string? number = null;
        IReadOnlyList<string>? cases = null;
        IReadOnlyList<string>? genders = null;
        if (parts.Length == 3)
        {
            var rest = parts[2];
            if (rest.Length == 2 && char.IsDigit(rest[0]))
            {
                person = (short)(rest[0] - '0');
                number = NumberLetter(rest[1]);
            }
            else
            {
                (cases, number, genders) = Nominal(rest);
            }
        }

        return new ParsingSpec
        {
            PartOfSpeech = "verb",
            Tense = tense,
            IsSecondForm = second,
            Voice = voice,
            IsDeponent = deponent,
            Mood = mood,
            Person = person,
            Cases = cases,
            Number = number,
            Genders = genders,
        };
    }

    /// <summary>Case letters, then one number letter, then gender letters.</summary>
    private static (IReadOnlyList<string> Cases, string Number, IReadOnlyList<string>? Genders) Nominal(string s, bool gendersOptional = false)
    {
        var i = 0;
        var cases = new List<string>();
        while (i < s.Length && s[i] is not ('S' or 'P'))
        {
            cases.Add(CaseLetters[s[i]]);
            i++;
        }

        if (cases.Contains("vocative"))
        {
            // The lexicon's V means "Vocative or nominative" (its descriptions say so).
            cases.Add("nominative");
        }

        if (cases.Count == 0 || i >= s.Length)
        {
            throw new FormatException("missing case or number");
        }

        var number = NumberLetter(s[i++]);
        var genders = new List<string>();
        for (; i < s.Length; i++)
        {
            genders.Add(GenderLetters[s[i]]);
        }

        if (genders.Count == 0 && !gendersOptional)
        {
            throw new FormatException("missing gender");
        }

        return (Canonical(cases, CaseOrder), number, genders.Count == 0 ? null : Canonical(genders, GenderOrder));
    }

    private static string NumberLetter(char c) => c switch
    {
        'S' => "singular",
        'P' => "plural",
        _ => throw new FormatException($"bad number letter '{c}'"),
    };

    internal static IReadOnlyList<string> Canonical(IEnumerable<string> values, string[] order)
    {
        var set = values.ToHashSet();
        return order.Where(set.Contains).ToArray();
    }

    /// <summary>
    /// The code of a parsing. Follows the lexicon's shapes; a parsing with several cases or
    /// genders writes every letter (<c>T-NASN</c> for τό, nominative or accusative), so
    /// <c>N-VSM</c> means vocative only and "Vocative or nominative" is <c>N-VNSM</c>.
    /// </summary>
    public static string Encode(ParsingSpec p)
    {
        var sb = new StringBuilder();
        switch (p.PartOfSpeech)
        {
            case "noun":
            case "adjective":
                sb.Append(p.PartOfSpeech == "noun" ? 'N' : 'A');
                var letters = NominalLetters(p);
                if (letters.Length > 0)
                {
                    sb.Append('-').Append(letters);
                }

                if (p.Subtype is not null)
                {
                    sb.Append('-').Append(p.Subtype switch
                    {
                        "person" => "P",
                        "location" => "L",
                        "title" => "T",
                        "gentilic" => "LG",
                        "comparative" => "C",
                        "superlative" => "S",
                        "numeral" => "NUI",
                        _ => throw new ArgumentException($"No code for subtype '{p.Subtype}'."),
                    });
                }
                break;
            case "article":
                sb.Append("T-").Append(NominalLetters(p));
                break;
            case "pronoun":
                sb.Append(p.Subtype switch
                {
                    "personal" => 'P',
                    "relative" => 'R',
                    "demonstrative" => 'D',
                    "reflexive" => 'F',
                    "reciprocal" => 'C',
                    "possessive" => 'S',
                    "interrogative" => 'I',
                    "indefinite" => 'X',
                    "correlative" => 'K',
                    _ => throw new ArgumentException($"No code for pronoun subtype '{p.Subtype}'."),
                }).Append('-');
                if (p.Person is not null)
                {
                    sb.Append(p.Person.Value);
                }

                if (p.Subtype == "possessive")
                {
                    sb.Append(NumberCode(p.PossessorNumber ?? throw new ArgumentException("Possessive without possessor number.")));
                }

                sb.Append(NominalLetters(p));
                break;
            case "verb":
                sb.Append("V-");
                if (p.IsSecondForm)
                {
                    sb.Append('2');
                }

                sb.Append(p.Tense switch
                {
                    "present" => 'P', "imperfect" => 'I', "future" => 'F', "aorist" => 'A', "perfect" => 'R', "pluperfect" => 'L',
                    _ => throw new ArgumentException($"No code for tense '{p.Tense}'."),
                });
                sb.Append((p.Voice, p.IsDeponent) switch
                {
                    ("active", false) => 'A',
                    ("middle", false) => 'M',
                    ("passive", false) => 'P',
                    ("middle-passive", false) => 'E',
                    ("middle", true) => 'D',
                    ("passive", true) => 'O',
                    ("middle-passive", true) => 'N',
                    _ => throw new ArgumentException($"No code for voice '{p.Voice}' (deponent {p.IsDeponent})."),
                });
                sb.Append(p.Mood switch
                {
                    "indicative" => 'I', "subjunctive" => 'S', "optative" => 'O', "imperative" => 'M', "infinitive" => 'N', "participle" => 'P',
                    _ => throw new ArgumentException($"No code for mood '{p.Mood}'."),
                });
                if (p.Mood == "participle")
                {
                    sb.Append('-').Append(NominalLetters(p));
                }
                else if (p.Mood != "infinitive")
                {
                    sb.Append('-').Append(p.Person).Append(NumberCode(p.Number));
                }
                break;
            case "adverb":
                sb.Append("ADV");
                break;
            case "conjunction":
                sb.Append("CONJ");
                break;
            case "preposition":
                sb.Append("PREP");
                break;
            case "interjection":
                sb.Append("INJ");
                break;
            case "particle":
                sb.Append(p.Subtype switch
                {
                    null => "PRT",
                    "negative" => "PRT-N",
                    "interrogative" => "PRT-I",
                    _ => throw new ArgumentException($"No code for particle subtype '{p.Subtype}'."),
                });
                break;
            case "indeclinable":
                sb.Append(p.Subtype switch
                {
                    "hebrew" => "HEB",
                    "aramaic" => "ARAM",
                    _ => throw new ArgumentException($"No code for indeclinable subtype '{p.Subtype}'."),
                });
                break;
            default:
                throw new ArgumentException($"No code for part of speech '{p.PartOfSpeech}'.");
        }

        return sb.ToString();
    }

    private static string NominalLetters(ParsingSpec p)
    {
        var sb = new StringBuilder();
        foreach (var c in p.Cases ?? [])
        {
            sb.Append(c switch
            {
                "vocative" => 'V', "nominative" => 'N', "genitive" => 'G', "dative" => 'D', "accusative" => 'A',
                _ => throw new ArgumentException($"No code for case '{c}'."),
            });
        }

        sb.Append(NumberCode(p.Number));
        foreach (var g in p.Genders ?? [])
        {
            sb.Append(g switch
            {
                "masculine" => 'M', "feminine" => 'F', "neuter" => 'N',
                _ => throw new ArgumentException($"No code for gender '{g}'."),
            });
        }

        return sb.ToString();
    }

    private static string NumberCode(string? number) => number switch
    {
        null => string.Empty,
        "singular" => "S",
        "plural" => "P",
        _ => throw new ArgumentException($"No code for number '{number}'."),
    };
}
