using System.Globalization;

namespace LearnGreekAPI.Content.Api;

/// <summary>
/// An immutable in-memory copy of the content versions, the 27 books and the verse index
/// (content-api.md 9.2). Built by <see cref="ContentSnapshotStore"/>; requests in flight keep the
/// instance they started with. Everything here is answered without a database query.
/// </summary>
public sealed class ContentSnapshot
{
    private ContentSnapshot(IReadOnlyDictionary<string, int> areaVersions, BookCatalog books, VerseIndex verses)
    {
        AreaVersions = areaVersions;
        Books = books;
        Verses = verses;
    }

    /// <summary><c>ContentAreas</c>: <c>text</c>, <c>vocabulary</c>, <c>grammar</c>, <c>all</c> → version.</summary>
    public IReadOnlyDictionary<string, int> AreaVersions { get; }

    public BookCatalog Books { get; }

    public VerseIndex Verses { get; }

    /// <summary>Builds a snapshot from plain rows (no database), so unit tests can make one.</summary>
    public static ContentSnapshot Create(
        IReadOnlyDictionary<string, int> areaVersions,
        IEnumerable<BookRow> books,
        IEnumerable<VerseIndexEntry> verses)
    {
        var index = new VerseIndex(verses);
        return new ContentSnapshot(
            new Dictionary<string, int>(areaVersions, StringComparer.Ordinal),
            BookCatalog.Build(books, index),
            index);
    }

    /// <summary>The version of a response that depends on these areas: the highest of their versions.</summary>
    public int VersionOf(IEnumerable<string> areas)
        => areas.Select(a => AreaVersions.GetValueOrDefault(a)).DefaultIfEmpty(0).Max();
}

/// <summary>A <c>Books</c> row as the snapshot loads it.</summary>
public sealed record BookRow(
    short Id,
    string UsfmCode,
    string OsisCode,
    string Name,
    string GreekTitle,
    string GreekShortTitle,
    short SortOrder,
    short ChapterCount);

/// <summary>One verse of the index: the columns needed to validate references, page and pick at random.</summary>
public sealed record VerseIndexEntry(int Ref, short BookId, short Chapter, short VerseNumber, short TokenCount)
{
    /// <summary>The 8-digit reference, zero-padded (<c>40001001</c>): the <c>VerseScores.VerseReference</c> format.</summary>
    public string CanonicalRef => Ref.ToString("D8", CultureInfo.InvariantCulture);
}

/// <summary>Every verse of the edition in canonical order (<c>Ref</c> ascending).</summary>
public sealed class VerseIndex
{
    private readonly VerseIndexEntry[] _entries;
    private readonly int[] _refs;

    public VerseIndex(IEnumerable<VerseIndexEntry> entries)
    {
        _entries = entries.OrderBy(e => e.Ref).ToArray();
        _refs = _entries.Select(e => e.Ref).ToArray();
    }

    public int Count => _entries.Length;

    public IReadOnlyList<VerseIndexEntry> Entries => _entries;

    public VerseIndexEntry this[int index] => _entries[index];

    /// <summary>The position of a verse in canonical order, or a negative number when the edition has no such verse.</summary>
    public int IndexOf(int verseRef) => Array.BinarySearch(_refs, verseRef);

    public bool TryFind(int verseRef, out VerseIndexEntry entry)
    {
        var i = IndexOf(verseRef);
        entry = i >= 0 ? _entries[i] : null!;
        return i >= 0;
    }
}

/// <summary>A book with its chapter structure, derived from the verse index.</summary>
public sealed class BookInfo
{
    public required short Id { get; init; }
    public required string UsfmCode { get; init; }
    public required string OsisCode { get; init; }
    public required string Name { get; init; }
    public required string GreekTitle { get; init; }
    public required string GreekShortTitle { get; init; }
    public required short SortOrder { get; init; }

    /// <summary>Index 0 = chapter 1: the highest verse number in the chapter.</summary>
    public required IReadOnlyList<int> ChapterLastVerses { get; init; }

    /// <summary>Chapter → verse numbers up to the chapter's last verse that this edition omits. Only chapters with omissions, ascending.</summary>
    public required IReadOnlyDictionary<int, IReadOnlyList<int>> MissingVerses { get; init; }

    public int ChapterCount => ChapterLastVerses.Count;

    public bool IsOmitted(int chapter, int verse)
        => MissingVerses.TryGetValue(chapter, out var missing) && missing.Contains(verse);
}

/// <summary>The 27 books in canonical order, with lookup by id and by alias (content-api.md 5.7).</summary>
public sealed class BookCatalog
{
    private readonly Dictionary<int, BookInfo> _byId;

    private BookCatalog(IReadOnlyList<BookInfo> books, BookAliases aliases)
    {
        Books = books;
        Aliases = aliases;
        _byId = books.ToDictionary(b => (int)b.Id);
    }

    /// <summary>In <c>SortOrder</c>.</summary>
    public IReadOnlyList<BookInfo> Books { get; }

    public BookAliases Aliases { get; }

    public bool TryGet(int id, out BookInfo book) => _byId.TryGetValue(id, out book!);

    /// <summary>Finds a book by any alias (id, USFM code, OSIS code, English name), case-insensitive.</summary>
    public bool TryFind(string alias, out BookInfo book)
    {
        book = null!;
        return Aliases.TryResolve(alias, out var id) && _byId.TryGetValue(id, out book!);
    }

    public static BookCatalog Build(IEnumerable<BookRow> rows, VerseIndex verses)
    {
        var bookRows = rows.OrderBy(b => b.SortOrder).ThenBy(b => b.Id).ToList();
        var byBook = verses.Entries.ToLookup(v => v.BookId);
        var books = bookRows.Select(b => BuildBook(b, byBook[b.Id])).ToList();
        return new BookCatalog(books, BookAliases.Build(bookRows));
    }

    private static BookInfo BuildBook(BookRow row, IEnumerable<VerseIndexEntry> verses)
    {
        var byChapter = verses
            .GroupBy(v => (int)v.Chapter)
            .ToDictionary(g => g.Key, g => g.Select(v => (int)v.VerseNumber).ToHashSet());
        var chapterCount = Math.Max(row.ChapterCount, byChapter.Count == 0 ? 0 : byChapter.Keys.Max());

        var lastVerses = new int[chapterCount];
        var missing = new Dictionary<int, IReadOnlyList<int>>();
        for (var chapter = 1; chapter <= chapterCount; chapter++)
        {
            if (!byChapter.TryGetValue(chapter, out var present))
            {
                continue;
            }

            var last = present.Max();
            lastVerses[chapter - 1] = last;
            var absent = Enumerable.Range(1, last).Where(v => !present.Contains(v)).ToArray();
            if (absent.Length > 0)
            {
                missing[chapter] = absent;
            }
        }

        return new BookInfo
        {
            Id = row.Id,
            UsfmCode = row.UsfmCode,
            OsisCode = row.OsisCode,
            Name = row.Name,
            GreekTitle = row.GreekTitle,
            GreekShortTitle = row.GreekShortTitle,
            SortOrder = row.SortOrder,
            ChapterLastVerses = lastVerses,
            MissingVerses = missing,
        };
    }
}
