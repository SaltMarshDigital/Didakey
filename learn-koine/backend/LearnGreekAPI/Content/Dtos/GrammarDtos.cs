using System.Text.Json;

namespace LearnGreekAPI.Content.Dtos;

/// <summary><c>GET /api/v1/grammar/word-lists</c> (content-api.md 4.6).</summary>
public sealed record WordListsResponse(int ContentVersion, IReadOnlyList<WordListDto> WordLists);

/// <summary><c>GET /api/v1/grammar/word-lists/{id}</c> (content-api.md 4.7).</summary>
public sealed record WordListResponse(int ContentVersion, WordListDto WordList, IReadOnlyList<WordListItemDto> Items);

/// <param name="Purpose"><c>quiz-gloss</c> or <c>reference</c>.</param>
public sealed record WordListDto(string Id, string Name, string Description, string Purpose, int ItemCount);

/// <param name="Parsing">The item's parsing where the list has one (articles, pronouns, adverbs, interjections).</param>
/// <param name="Data">The item's <c>jsonb</c> data re-emitted as a JSON value (not a string), e.g. an article's case/number/gender.</param>
public sealed record WordListItemDto(
    int Id,
    string Text,
    string MatchKey,
    string? Gloss,
    ParsingDto? Parsing,
    JsonElement? Data);
