using System.Text.Json;
using LearnGreekAPI.Content.Api;
using LearnGreekAPI.Content.Seed;
using LearnGreekAPI.Models.Data.Content;

namespace LearnGreekAPI.Tests.Content.Api;

/// <summary>
/// A snapshot built without a database from <c>content-seed/books.json</c> (the 27 real books and their
/// chapter verse counts), minus the verses the SR edition omits that the tests use: Matthew 17:21 and John 8:1–11.
/// </summary>
internal static class TestContent
{
    public static readonly int[] OmittedRefs = [40017021, .. Enumerable.Range(1, 11).Select(v => 43008000 + v)];

    public static IReadOnlyList<BookRow> Books { get; } = LoadBooks();

    public static ContentSnapshot Snapshot { get; } = ContentSnapshot.Create(
        new Dictionary<string, int> { ["text"] = 40, ["vocabulary"] = 38, ["grammar"] = 12, ["all"] = 42 },
        Books,
        LoadBookRecords()
            .SelectMany(b => b.ChapterVerseCounts.SelectMany((count, i) => Enumerable.Range(1, count)
                .Select(v => new VerseIndexEntry(Verse.ComputeRef(b.Id, i + 1, v), b.Id, (short)(i + 1), (short)v, 10))))
            .Where(e => !OmittedRefs.Contains(e.Ref)));

    private static List<BookRecord> LoadBookRecords()
    {
        var json = File.ReadAllText(Path.Combine(RepoPaths.Root, "content-seed", "books.json"));
        return JsonSerializer.Deserialize<BooksFile>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!.Books;
    }

    private static List<BookRow> LoadBooks()
        => LoadBookRecords()
            .Select(b => new BookRow(b.Id, b.UsfmCode, ContentSeedBuilder.OsisCodes[b.UsfmCode], b.Name, "", b.GreekShortTitle,
                b.SortOrder, (short)b.ChapterVerseCounts.Count))
            .ToList();
}
