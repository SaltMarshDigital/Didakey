namespace LearnGreekAPI.Content.Seed;

/// <summary>
/// The SR <c>x-morph</c> attribute decoded (content-schema.md section 6.3 step 1):
/// <c>Gr,{part of speech},{mood}{tense}{voice}{person}{case}{gender}{number}</c>, with <c>.</c>
/// for an empty slot. Parts of speech: N noun, A adjective, S substantival adjective,
/// E determiner (article and determiner-like adjectives and pronouns), R pronoun, V verb,
/// P preposition, C conjunction, D adverb, T particle, I interjection. Tense E is perfect.
/// </summary>
public sealed record SrMorph(
    char PartOfSpeech,
    string? Mood,
    string? Tense,
    string? Voice,
    short? Person,
    string? Case,
    string? Gender,
    string? Number)
{
    /// <summary>Allowed letters per slot, as they occur in <c>SR-usfm/</c>.</summary>
    private static readonly string[] Slots = [".ISOMNP", ".PIFAEL", ".AMP", ".123", ".NGDAV", ".MFN", ".SP"];
    private const string PartsOfSpeech = "NASERVPCDTI";

    /// <summary>Decodes a code, or returns null when it is not a valid SR code.</summary>
    public static SrMorph? TryParse(string code)
    {
        if (code.Length != 12 || !code.StartsWith("Gr,") || code[4] != ',' || !PartsOfSpeech.Contains(code[3]))
        {
            return null;
        }

        var slots = code.AsSpan(5);
        for (var i = 0; i < 7; i++)
        {
            if (!Slots[i].Contains(slots[i]))
            {
                return null;
            }
        }

        return new SrMorph(
            code[3],
            slots[0] switch
            {
                'I' => "indicative", 'S' => "subjunctive", 'O' => "optative", 'M' => "imperative",
                'N' => "infinitive", 'P' => "participle", _ => null,
            },
            slots[1] switch
            {
                'P' => "present", 'I' => "imperfect", 'F' => "future", 'A' => "aorist",
                'E' => "perfect", 'L' => "pluperfect", _ => null,
            },
            slots[2] switch { 'A' => "active", 'M' => "middle", 'P' => "passive", _ => null },
            slots[3] == '.' ? null : (short)(slots[3] - '0'),
            slots[4] switch
            {
                'N' => "nominative", 'G' => "genitive", 'D' => "dative", 'A' => "accusative", 'V' => "vocative", _ => null,
            },
            slots[5] switch { 'M' => "masculine", 'F' => "feminine", 'N' => "neuter", _ => null },
            slots[6] switch { 'S' => "singular", 'P' => "plural", _ => null });
    }

    public static SrMorph Parse(string code)
        => TryParse(code) ?? throw new FormatException($"'{code}' is not a valid SR x-morph code.");

    public bool HasVerbInflection => Mood is not null && Tense is not null && Voice is not null;
}
