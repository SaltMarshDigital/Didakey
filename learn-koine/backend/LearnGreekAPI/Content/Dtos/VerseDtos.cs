namespace LearnGreekAPI.Content.Dtos;

/// <summary><c>GET /api/v1/verses/{ref}</c> (content-api.md 4.4).</summary>
public sealed record VerseResponse(int ContentVersion, VerseDto Verse);

/// <summary><c>GET /api/v1/verses/random</c> (content-api.md 4.5): the verse body plus <c>excludeIgnored</c> (5.8).</summary>
public sealed record RandomVerseResponse(int ContentVersion, bool ExcludeIgnored, VerseDto Verse);

/// <param name="Ref">8 digits, zero-padded: the <c>VerseScores.VerseReference</c> format.</param>
/// <param name="OsisRef"><c>Matt.1.1</c>.</param>
/// <param name="PreviousRef">The neighbouring existing verse in canonical order, across chapters and books; null at the start.</param>
/// <param name="NextRef">As <paramref name="PreviousRef"/>; null at the end.</param>
/// <param name="Words">In position order; null when <c>include=text</c>.</param>
public sealed record VerseDto(
    string Ref,
    string OsisRef,
    VerseBookDto Book,
    int Chapter,
    int VerseNumber,
    string Text,
    string? PreviousRef,
    string? NextRef,
    IReadOnlyList<WordDto>? Words);

public sealed record VerseBookDto(int Id, string Osis, string Name, string GreekShortTitle);

/// <summary>An item of <c>verse.words</c> (content-api.md 4.3).</summary>
/// <param name="Text">Spelling, no punctuation except <c>ʼ</c>. Display text is <c>prefix + text + suffix</c>.</param>
/// <param name="Gloss"><c>Token.Gloss ?? WordForm.Gloss ?? Lemma.Gloss</c>.</param>
/// <param name="Parsing">The in-context parsing.</param>
/// <param name="LegacyParse">content-api.md 5.1 and 5.5. Removed in C7.</param>
/// <param name="AcceptedParsing">Articles only (5.5); null for every other word.</param>
/// <param name="QuizGloss">Prepositions and conjunctions only (5.6); null otherwise.</param>
public sealed record WordDto(
    int Position,
    string Text,
    string Prefix,
    string Suffix,
    int FormId,
    LemmaRefDto Lemma,
    string Gloss,
    ParsingDto Parsing,
    string LegacyParse,
    AcceptedParsingDto? AcceptedParsing,
    string? QuizGloss);

/// <summary>Every case, number and gender an article spelling can have (content-api.md 5.5), each in canonical order.</summary>
public sealed record AcceptedParsingDto(IReadOnlyList<string> Cases, IReadOnlyList<string> Numbers, IReadOnlyList<string> Genders);
