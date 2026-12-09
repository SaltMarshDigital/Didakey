using LearnGreekAPI.Content.Legacy;
using LearnGreekAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace LearnGreekAPI.Content.Queries;

/// <summary>
/// The <c>articles</c>, <c>prepositions</c> and <c>conjunctions</c> list items a set of words needs, keyed by
/// <c>MatchKey</c> (content-api.md 5.5 and 5.6). A word is matched by its <c>WordForm.MatchKey</c>, against the list
/// chosen by its in-context part of speech.
/// </summary>
public sealed class WordListLookup
{
    public const string Articles = "articles";
    public const string Prepositions = "prepositions";
    public const string Conjunctions = "conjunctions";

    public static readonly WordListLookup Empty = new([]);

    private readonly Dictionary<string, LenientArticle> _articles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string?> _prepositions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string?> _conjunctions = new(StringComparer.Ordinal);

    /// <param name="items">List items of any list; only the three lists above are kept.</param>
    public WordListLookup(IEnumerable<WordListItemRow> items)
    {
        foreach (var item in items)
        {
            switch (item.WordListId)
            {
                case Articles when item.Data is not null:
                    _articles[item.MatchKey] = LenientArticle.FromListData(item.Data);
                    break;
                case Prepositions:
                    _prepositions[item.MatchKey] = item.Gloss;
                    break;
                case Conjunctions:
                    _conjunctions[item.MatchKey] = item.Gloss;
                    break;
            }
        }
    }

    /// <summary>The list a word of this part of speech is matched against, or null.</summary>
    public static string? ListFor(string partOfSpeech) => partOfSpeech switch
    {
        "article" => Articles,
        "preposition" => Prepositions,
        "conjunction" => Conjunctions,
        _ => null,
    };

    /// <summary>
    /// One query for the list items of the words' keys: <c>WordListId IN (…) AND MatchKey = ANY(@keys)</c>, served
    /// by the unique index <c>(WordListId, MatchKey)</c>. No query when no word is an article, preposition or
    /// conjunction.
    /// </summary>
    public static async Task<WordListLookup> LoadAsync(AppDbContext db, IEnumerable<WordRow> words, CancellationToken ct)
    {
        var keys = words
            .Where(w => ListFor(w.Parsing.PartOfSpeech) is not null)
            .Select(w => w.MatchKey)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (keys.Length == 0)
        {
            return Empty;
        }

        string[] lists = [Articles, Prepositions, Conjunctions];
        var items = await db.WordListItems.AsNoTracking()
            .Where(i => lists.Contains(i.WordListId) && keys.Contains(i.MatchKey))
            .Select(i => new WordListItemRow(i.WordListId, i.MatchKey, i.Gloss, i.Data))
            .ToListAsync(ct);
        return new WordListLookup(items);
    }

    /// <summary>Every item of the three lists, for the contract test and bulk work.</summary>
    public static async Task<WordListLookup> LoadAllAsync(AppDbContext db, CancellationToken ct)
    {
        string[] lists = [Articles, Prepositions, Conjunctions];
        var items = await db.WordListItems.AsNoTracking()
            .Where(i => lists.Contains(i.WordListId))
            .Select(i => new WordListItemRow(i.WordListId, i.MatchKey, i.Gloss, i.Data))
            .ToListAsync(ct);
        return new WordListLookup(items);
    }

    /// <summary>The lenient article for a spelling, or null when the <c>articles</c> list has no such item.</summary>
    public LenientArticle? Article(string matchKey) => _articles.GetValueOrDefault(matchKey);

    /// <summary>Whether the list for this part of speech has an item for the key (false for other parts of speech).</summary>
    public bool HasItem(string partOfSpeech, string matchKey) => ListFor(partOfSpeech) switch
    {
        Articles => _articles.ContainsKey(matchKey),
        Prepositions => _prepositions.ContainsKey(matchKey),
        Conjunctions => _conjunctions.ContainsKey(matchKey),
        _ => false,
    };

    /// <summary>
    /// <c>quizGloss</c> (content-api.md 5.6): for a preposition or conjunction, the gloss of its list item, or
    /// <paramref name="fallback"/> (the word's gloss) when there is no item or it has no gloss; null for every other
    /// part of speech.
    /// </summary>
    public string? QuizGloss(string partOfSpeech, string matchKey, string fallback) => partOfSpeech switch
    {
        "preposition" => _prepositions.GetValueOrDefault(matchKey) ?? fallback,
        "conjunction" => _conjunctions.GetValueOrDefault(matchKey) ?? fallback,
        _ => null,
    };
}

/// <summary>The columns of a <c>WordListItems</c> row the verse endpoints need.</summary>
public sealed record WordListItemRow(string WordListId, string MatchKey, string? Gloss, string? Data);
