using System.Globalization;
using System.Text;

namespace LearnGreekAPI.Content.Api;

/// <summary>
/// Book aliases (content-api.md 5.7). Each book has four: its id (<c>44</c>), USFM code (<c>ACT</c>),
/// OSIS code (<c>Acts</c>) and English name (<c>1 Corinthians</c>). A lookup key is the text lower-cased
/// with spaces, hyphens and underscores removed, so <c>1-Corinthians</c>, <c>1 corinthians</c> and
/// <c>1Corinthians</c> are the same. Further abbreviations are not accepted.
/// </summary>
public sealed class BookAliases
{
    private readonly Dictionary<string, short> _keys;

    private BookAliases(Dictionary<string, short> keys) => _keys = keys;

    /// <summary>Every distinct key and the book it names.</summary>
    public IReadOnlyDictionary<string, short> Keys => _keys;

    /// <summary>The four aliases of a book, before normalisation.</summary>
    public static IEnumerable<string> AliasesOf(BookRow book)
        => [book.Id.ToString(CultureInfo.InvariantCulture), book.UsfmCode, book.OsisCode, book.Name];

    /// <summary>The lookup key of an alias: trimmed, lower-case (invariant), without spaces, hyphens or underscores.</summary>
    public static string Key(string alias)
    {
        var sb = new StringBuilder(alias.Length);
        foreach (var c in alias.Trim())
        {
            if (c is not (' ' or '-' or '_'))
            {
                sb.Append(char.ToLowerInvariant(c));
            }
        }

        return sb.ToString();
    }

    /// <summary>Builds the alias table; throws when one key would name two books.</summary>
    public static BookAliases Build(IEnumerable<BookRow> books)
    {
        var keys = new Dictionary<string, short>(StringComparer.Ordinal);
        foreach (var book in books)
        {
            foreach (var alias in AliasesOf(book))
            {
                var key = Key(alias);
                if (key.Length == 0)
                {
                    continue;
                }

                if (keys.TryGetValue(key, out var other) && other != book.Id)
                {
                    throw new InvalidOperationException($"Book alias '{key}' names both book {other} and book {book.Id}.");
                }

                keys[key] = book.Id;
            }
        }

        return new BookAliases(keys);
    }

    public bool TryResolve(string? alias, out short bookId)
    {
        bookId = 0;
        return alias is not null && _keys.TryGetValue(Key(alias), out bookId);
    }
}
