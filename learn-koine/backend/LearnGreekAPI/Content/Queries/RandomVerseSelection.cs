using LearnGreekAPI.Content.Api;

namespace LearnGreekAPI.Content.Queries;

/// <summary>The filters of <c>verses/random</c> (content-api.md 4.5); null means "any".</summary>
public sealed record RandomVerseFilters(
    IReadOnlySet<short>? Books = null,
    int? Chapter = null,
    int? MinWords = null,
    int? MaxWords = null)
{
    public bool Matches(VerseIndexEntry v)
        => (Books is null || Books.Contains(v.BookId))
           && (Chapter is null || v.Chapter == Chapter)
           && (MinWords is null || v.TokenCount >= MinWords)
           && (MaxWords is null || v.TokenCount <= MaxWords);
}

/// <summary>
/// Picks a random verse from the in-memory verse index (content-api.md 5.8): uniform over the verses matching the
/// filters, minus <c>exclude</c>; when <c>exclude</c> leaves none, it is ignored. No SQL. Pure given the
/// <see cref="Random"/>.
/// </summary>
public static class RandomVerseSelection
{
    /// <returns>Null when the filters match nothing; otherwise the verse and whether <c>exclude</c> was ignored.</returns>
    public static (VerseIndexEntry Entry, bool ExcludeIgnored)? Pick(
        VerseIndex index, RandomVerseFilters filters, IReadOnlySet<int> exclude, Random random)
    {
        var matching = new List<VerseIndexEntry>();
        var remaining = new List<VerseIndexEntry>();
        foreach (var v in index.Entries)
        {
            if (!filters.Matches(v))
            {
                continue;
            }

            matching.Add(v);
            if (!exclude.Contains(v.Ref))
            {
                remaining.Add(v);
            }
        }

        if (matching.Count == 0)
        {
            return null;
        }

        return remaining.Count > 0
            ? (remaining[random.Next(remaining.Count)], false)
            : (matching[random.Next(matching.Count)], true);
    }
}
