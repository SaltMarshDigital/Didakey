using System.Globalization;
using LearnGreekAPI.Content.Api;

namespace LearnGreekAPI.Content.Dtos;

/// <summary><c>GET /api/v1/books</c> (content-api.md 4.2).</summary>
public sealed record BooksResponse(int ContentVersion, IReadOnlyList<BookDto> Books);

/// <param name="ChapterLastVerses">Index 0 = chapter 1: the highest verse number in the chapter.</param>
/// <param name="MissingVerses">Chapter number (string key) → verse numbers this edition omits; <c>{}</c> when none.</param>
public sealed record BookDto(
    int Id,
    string Usfm,
    string Osis,
    string Name,
    string GreekTitle,
    string GreekShortTitle,
    IReadOnlyList<int> ChapterLastVerses,
    IReadOnlyDictionary<string, IReadOnlyList<int>> MissingVerses)
{
    public static BookDto From(BookInfo book) => new(
        book.Id,
        book.UsfmCode,
        book.OsisCode,
        book.Name,
        book.GreekTitle,
        book.GreekShortTitle,
        book.ChapterLastVerses,
        book.MissingVerses
            .OrderBy(m => m.Key)
            .ToDictionary(m => m.Key.ToString(CultureInfo.InvariantCulture), m => m.Value));
}
