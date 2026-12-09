using LearnGreekAPI.Content.Api;
using LearnGreekAPI.Content.Queries;
using Microsoft.Extensions.Primitives;

namespace LearnGreekAPI.Tests.Content.Api;

/// <summary>Plan item C3.2: random selection (content-api.md 5.8), previous/next and query parameters, with no database.</summary>
public class VerseSelectionTests
{
    private static readonly ContentSnapshot Snapshot = TestContent.Snapshot;

    private static IReadOnlySet<int> RefsOf(short book) => Snapshot.Verses.Entries.Where(v => v.BookId == book).Select(v => v.Ref).ToHashSet();

    [Fact]
    public void PicksOnlyFromTheBookAndHonoursExclude()
    {
        var filters = new RandomVerseFilters(Books: new HashSet<short> { 64 });
        var all = RefsOf(64);
        var random = new Random(7);
        for (var i = 0; i < 200; i++)
        {
            var (entry, ignored) = RandomVerseSelection.Pick(Snapshot.Verses, filters, new HashSet<int>(), random)!.Value;
            Assert.Equal(64, entry.BookId);
            Assert.False(ignored);
        }

        var keep = all.Min();
        var exclude = all.Where(r => r != keep).ToHashSet();
        for (var i = 0; i < 50; i++)
        {
            var (entry, ignored) = RandomVerseSelection.Pick(Snapshot.Verses, filters, exclude, random)!.Value;
            Assert.Equal(keep, entry.Ref);
            Assert.False(ignored);
        }
    }

    [Fact]
    public void ExcludeIsIgnoredWhenItLeavesNothing()
    {
        var filters = new RandomVerseFilters(Books: new HashSet<short> { 64 });
        var (entry, ignored) = RandomVerseSelection.Pick(Snapshot.Verses, filters, RefsOf(64), new Random(1))!.Value;
        Assert.True(ignored);
        Assert.Equal(64, entry.BookId);
    }

    [Fact]
    public void IsUniformOverTheMatchingVerses()
    {
        // Philemon has 25 verses: 25,000 draws give about 1,000 each.
        var filters = new RandomVerseFilters(Books: new HashSet<short> { 57 });
        var counts = new Dictionary<int, int>();
        var random = new Random(42);
        for (var i = 0; i < 25_000; i++)
        {
            var r = RandomVerseSelection.Pick(Snapshot.Verses, filters, new HashSet<int>(), random)!.Value.Entry.Ref;
            counts[r] = counts.GetValueOrDefault(r) + 1;
        }

        Assert.Equal(25, counts.Count);
        Assert.All(counts.Values, c => Assert.InRange(c, 850, 1150));
    }

    [Fact]
    public void ChapterAndWordCountsFilter()
    {
        var random = new Random(3);
        var (entry, _) = RandomVerseSelection.Pick(Snapshot.Verses, new RandomVerseFilters(new HashSet<short> { 43 }, Chapter: 8), new HashSet<int>(), random)!.Value;
        Assert.Equal(43, entry.BookId);
        Assert.Equal(8, entry.Chapter);
        Assert.InRange(entry.VerseNumber, 12, 59); // John 8:1–11 are omitted

        // The test snapshot gives every verse 10 words.
        Assert.Null(RandomVerseSelection.Pick(Snapshot.Verses, new RandomVerseFilters(MinWords: 11), new HashSet<int>(), random));
        Assert.NotNull(RandomVerseSelection.Pick(Snapshot.Verses, new RandomVerseFilters(MinWords: 10, MaxWords: 10), new HashSet<int>(), random));
        Assert.Null(RandomVerseSelection.Pick(Snapshot.Verses, new RandomVerseFilters(new HashSet<short> { 64 }, Chapter: 2), new HashSet<int>(), random));
    }

    [Theory]
    [InlineData(40001001, null, "40001002")]
    [InlineData(40001025, "40001024", "40002001")]
    [InlineData(40017020, "40017019", "40017022")]
    [InlineData(40028020, "40028019", "41001001")]
    [InlineData(43008012, "43007053", "43008013")] // the test snapshot keeps John 7:53; omits 8:1–11
    [InlineData(66022021, "66022020", null)]
    public void PreviousAndNextRollOverAndSkipOmittedVerses(int verseRef, string? previous, string? next)
    {
        Assert.True(Snapshot.Verses.TryFind(verseRef, out var entry));
        var dto = VerseQueries.ToDto(entry, "", Snapshot, null);
        Assert.Equal(previous, dto.PreviousRef);
        Assert.Equal(next, dto.NextRef);
        Assert.Equal(verseRef.ToString("D8"), dto.Ref);
        Assert.Null(dto.Words);
    }

    [Fact]
    public void OsisRefAndBook()
    {
        Assert.True(Snapshot.Verses.TryFind(46001001, out var entry));
        var dto = VerseQueries.ToDto(entry, "", Snapshot, null);
        Assert.Equal("1Cor.1.1", dto.OsisRef);
        Assert.Equal(46, dto.Book.Id);
        Assert.Equal("1 Corinthians", dto.Book.Name);
    }

    [Theory]
    [InlineData(null, true, true)]
    [InlineData("words", true, true)]
    [InlineData(" TEXT ", true, false)]
    [InlineData("chapter", false, true)]
    [InlineData("", false, true)]
    public void IncludeParameter(string? value, bool ok, bool withWords)
    {
        var raw = value is null ? StringValues.Empty : new StringValues(value);
        Assert.Equal(ok, ContentQueryParameters.TryParseInclude(raw, out var words, out var problem));
        if (ok)
        {
            Assert.Equal(withWords, words);
            Assert.Null(problem);
        }
        else
        {
            Assert.Equal(ContentProblemTypes.InvalidParameter, problem!.Type);
        }
    }

    [Fact]
    public void IncludeGivenTwiceIsInvalid()
        => Assert.False(ContentQueryParameters.TryParseInclude(new StringValues(["words", "text"]), out _, out _));

    [Fact]
    public void RepeatableParametersAcceptRepetitionAndCommas()
    {
        Assert.Equal(["MAT", "JHN", "Rev"], ContentQueryParameters.SplitRepeatable(new StringValues(["MAT, JHN", " ,Rev"])));
        Assert.Empty(ContentQueryParameters.SplitRepeatable(StringValues.Empty));
    }

    [Theory]
    [InlineData("5", true, 5)]
    [InlineData(" 200 ", true, 200)]
    [InlineData("0", false, null)]
    [InlineData("201", false, null)]
    [InlineData("+5", false, null)]
    [InlineData("-1", false, null)]
    [InlineData("5.0", false, null)]
    [InlineData("99999999999", false, null)]
    public void IntegerParameters(string value, bool ok, int? expected)
    {
        Assert.Equal(ok, ContentQueryParameters.TryParseInt(new StringValues(value), "minWords", 1, 200, out var parsed, out var error));
        Assert.Equal(expected, parsed);
        Assert.Equal(ok, error is null);
    }
}
