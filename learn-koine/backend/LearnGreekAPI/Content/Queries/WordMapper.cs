using LearnGreekAPI.Content.Dtos;
using LearnGreekAPI.Content.Legacy;
using LearnGreekAPI.Models.Data.Content;

namespace LearnGreekAPI.Content.Queries;

/// <summary>
/// One token as the verse query reads it: a flat row of the token, its form, lemma and parsing columns
/// (content-api.md 8). <see cref="Lemma"/> and <see cref="Parsing"/> are untracked objects built by the projection,
/// holding only the columns the API uses.
/// </summary>
public sealed record WordRow(
    short Position,
    string Text,
    string Prefix,
    string Suffix,
    string? TokenGloss,
    int FormId,
    string MatchKey,
    string? FormGloss,
    Lemma Lemma,
    Parsing Parsing);

/// <summary>Builds the <c>Word</c> shape (content-api.md 4.3) from a <see cref="WordRow"/>. Pure.</summary>
public static class WordMapper
{
    public static WordDto ToDto(WordRow r, WordListLookup lists)
    {
        var gloss = r.TokenGloss ?? r.FormGloss ?? r.Lemma.Gloss;
        var isArticle = r.Parsing.PartOfSpeech == "article";
        var article = isArticle ? lists.Article(r.MatchKey) ?? LenientArticle.FromParsing(r.Parsing) : null;

        return new WordDto(
            r.Position,
            r.Text,
            r.Prefix,
            r.Suffix,
            r.FormId,
            LemmaRefDto.From(r.Lemma),
            gloss,
            ParsingDto.From(r.Parsing),
            LegacyParse.ForWord(r.Parsing, article),
            article is null ? null : new AcceptedParsingDto(article.Cases, article.Numbers, article.Genders),
            lists.QuizGloss(r.Parsing.PartOfSpeech, r.MatchKey, gloss));
    }
}
