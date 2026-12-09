namespace LearnGreekAPI.Content.Dtos;

/// <summary>
/// The <c>Parsing</c> shape (content-api.md 4.3): one row of <c>Parsings</c>, every value lower case from
/// <c>ContentVocabulary</c>. Built inside EF projections (no entity is materialised), so it is a plain record.
/// </summary>
public sealed record ParsingDto(
    string Code,
    string PartOfSpeech,
    string? Subtype,
    string? Tense,
    bool IsSecondForm,
    string? Voice,
    bool IsDeponent,
    string? Mood,
    int? Person,
    string[]? Cases,
    string? Number,
    string[]? Genders,
    string Description);
