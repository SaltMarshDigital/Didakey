using System.Globalization;
using System.Text.RegularExpressions;

namespace LearnGreekAPI.Content.Api;

/// <summary>
/// A verse reference as a client wrote it, before it is checked against the edition (content-api.md 5.7).
/// Accepted forms, after trimming, case-insensitive, at most 40 characters:
/// legacy <c>44021036</c> (book 2 digits, chapter 3, verse 3) and dotted <c>Acts.21.36</c>, whose book part
/// is any book alias (<see cref="BookAliases"/>).
/// </summary>
public readonly partial record struct VerseReference(string Book, int Chapter, int Verse)
{
    public const int MaxLength = 40;

    [GeneratedRegex("^[0-9]{8}$", RegexOptions.CultureInvariant)]
    private static partial Regex LegacyPattern();

    [GeneratedRegex(@"^(?<book>[^.]+)\.(?<chapter>[0-9]{1,3})\.(?<verse>[0-9]{1,3})$", RegexOptions.CultureInvariant)]
    private static partial Regex DottedPattern();

    /// <summary>Checks the syntax only. On failure <paramref name="problem"/> is <c>invalid-reference</c>.</summary>
    public static bool TryParse(string? input, out VerseReference reference, out ContentProblem? problem)
    {
        reference = default;
        problem = null;
        var text = input?.Trim() ?? string.Empty;

        if (text.Length == 0 || text.Length > MaxLength)
        {
            problem = ContentProblems.InvalidReference(input,
                $"A verse reference has 1 to {MaxLength} characters, such as 40001001 or Matt.1.1.");
            return false;
        }

        if (LegacyPattern().IsMatch(text))
        {
            reference = new VerseReference(
                int.Parse(text.AsSpan(0, 2), CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture),
                int.Parse(text.AsSpan(2, 3), CultureInfo.InvariantCulture),
                int.Parse(text.AsSpan(5, 3), CultureInfo.InvariantCulture));
        }
        else if (DottedPattern().Match(text) is { Success: true } m)
        {
            reference = new VerseReference(
                m.Groups["book"].Value,
                int.Parse(m.Groups["chapter"].ValueSpan, CultureInfo.InvariantCulture),
                int.Parse(m.Groups["verse"].ValueSpan, CultureInfo.InvariantCulture));
        }
        else
        {
            problem = ContentProblems.InvalidReference(input,
                $"'{text}' is not a verse reference. Use 8 digits (40001001) or book.chapter.verse (Matt.1.1).");
            return false;
        }

        if (reference.Chapter == 0 || reference.Verse == 0)
        {
            problem = ContentProblems.InvalidReference(input, "Chapter and verse numbers start at 1.");
            reference = default;
            return false;
        }

        return true;
    }

    /// <summary>
    /// Parses a reference and finds the verse in the snapshot (no database query). On failure
    /// <paramref name="problem"/> is <c>invalid-reference</c>, <c>book-not-found</c>, <c>chapter-not-found</c>,
    /// <c>verse-not-found</c> or <c>verse-omitted</c>.
    /// </summary>
    public static bool TryResolve(string? input, ContentSnapshot snapshot, out VerseIndexEntry entry, out ContentProblem? problem)
    {
        entry = null!;
        if (!TryParse(input, out var reference, out problem))
        {
            return false;
        }

        if (!snapshot.Books.TryFind(reference.Book, out var book))
        {
            problem = ContentProblems.BookNotFound(input, $"No New Testament book is called '{reference.Book}'.");
            return false;
        }

        if (reference.Chapter > book.ChapterCount)
        {
            problem = ContentProblems.ChapterNotFound(input,
                $"{book.Name} has {book.ChapterCount} chapter{(book.ChapterCount == 1 ? "" : "s")}.");
            return false;
        }

        var lastVerse = book.ChapterLastVerses[reference.Chapter - 1];
        if (reference.Verse > lastVerse)
        {
            problem = ContentProblems.VerseNotFound(input, $"{book.Name} {reference.Chapter} has {lastVerse} verses.");
            return false;
        }

        var verseRef = Models.Data.Content.Verse.ComputeRef(book.Id, reference.Chapter, reference.Verse);
        if (book.IsOmitted(reference.Chapter, reference.Verse) || !snapshot.Verses.TryFind(verseRef, out entry))
        {
            problem = ContentProblems.VerseOmitted(input,
                $"{book.Name} {reference.Chapter}:{reference.Verse} is not part of the Statistical Restoration text.");
            return false;
        }

        return true;
    }
}
