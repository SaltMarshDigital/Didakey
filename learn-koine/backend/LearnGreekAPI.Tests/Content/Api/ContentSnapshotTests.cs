using LearnGreekAPI.Content.Api;

namespace LearnGreekAPI.Tests.Content.Api;

/// <summary>Plan item C3.1: the snapshot derives chapter structure from the verse index (content-api.md 4.2, 9.2).</summary>
public class ContentSnapshotTests
{
    [Fact]
    public void ChapterLastVersesAndMissingVerses()
    {
        Assert.True(TestContent.Snapshot.Books.TryGet(40, out var matthew));
        Assert.Equal(28, matthew.ChapterCount);
        Assert.Equal(27, matthew.ChapterLastVerses[16]);
        Assert.Equal([21], matthew.MissingVerses[17]);
        Assert.True(matthew.IsOmitted(17, 21));
        Assert.False(matthew.IsOmitted(17, 20));

        Assert.True(TestContent.Snapshot.Books.TryGet(43, out var john));
        Assert.Equal(Enumerable.Range(1, 11), john.MissingVerses[8]);
    }

    [Fact]
    public void BooksInSortOrder()
        => Assert.Equal(Enumerable.Range(40, 27), TestContent.Snapshot.Books.Books.Select(b => (int)b.Id));

    [Fact]
    public void VersionOfIsTheHighestAreaVersion()
    {
        var s = TestContent.Snapshot;
        Assert.Equal(40, s.VersionOf(["text"]));
        Assert.Equal(40, s.VersionOf(["text", "grammar"]));
        Assert.Equal(42, s.VersionOf(["all"]));
    }

    [Fact]
    public void VerseIndexIsSortedAndSearchable()
    {
        var index = new VerseIndex([new(40001002, 40, 1, 2, 5), new(40001001, 40, 1, 1, 7)]);
        Assert.Equal(0, index.IndexOf(40001001));
        Assert.True(index.IndexOf(40001003) < 0);
        Assert.True(index.TryFind(40001002, out var e));
        Assert.Equal(5, e.TokenCount);
    }
}
