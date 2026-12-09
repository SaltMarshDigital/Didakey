namespace LearnGreekAPI.Content;

/// <summary>
/// The allowed values of the enumerated text columns of the content tables
/// (content-schema.md sections 2.4, 3 and 4). Each list is enforced by a check
/// constraint, so adding a value is a migration that only changes a constraint.
/// </summary>
public static class ContentVocabulary
{
    public static readonly string[] PartsOfSpeech =
    [
        "noun", "adjective", "article", "pronoun", "verb", "adverb",
        "conjunction", "preposition", "particle", "interjection", "indeclinable",
    ];

    /// <summary>All parsing subtypes; which ones apply depends on the part of speech.</summary>
    public static readonly string[] Subtypes =
    [
        // pronoun
        "personal", "relative", "demonstrative", "reflexive", "reciprocal",
        "possessive", "interrogative", "indefinite", "correlative",
        // noun
        "person", "location", "title", "gentilic",
        // adjective
        "comparative", "superlative", "numeral",
        // particle ("interrogative" is listed above)
        "negative",
        // indeclinable
        "hebrew", "aramaic",
    ];

    public static readonly string[] Tenses = ["present", "imperfect", "future", "aorist", "perfect", "pluperfect"];
    public static readonly string[] Voices = ["active", "middle", "passive", "middle-passive"];
    public static readonly string[] Moods = ["indicative", "subjunctive", "optative", "imperative", "infinitive", "participle"];
    public static readonly string[] Cases = ["nominative", "genitive", "dative", "accusative", "vocative"];
    public static readonly string[] Numbers = ["singular", "plural"];
    public static readonly string[] Genders = ["masculine", "feminine", "neuter"];

    public static readonly string[] DeckKinds = ["frequency", "book"];
    public static readonly string[] WordListPurposes = ["quiz-gloss", "reference"];
    public static readonly string[] ParadigmKinds = ["verb", "noun", "article", "pronoun"];
    public static readonly string[] ParadigmAxes = ["person", "number", "case", "gender"];

    public static readonly string[] ReleaseKinds = ["seed", "edit"];
    public static readonly string[] AreaIds = ["text", "vocabulary", "grammar", "all"];
    public static readonly string[] EditOperations = ["update", "insert", "delete"];
}
