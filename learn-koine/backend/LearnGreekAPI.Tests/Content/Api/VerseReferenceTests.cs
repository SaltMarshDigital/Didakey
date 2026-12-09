using LearnGreekAPI.Content.Api;

namespace LearnGreekAPI.Tests.Content.Api;

/// <summary>Plan item C3.1: every case of content-api.md section 5.7.</summary>
public class VerseReferenceTests
{
    [Theory]
    [InlineData("40001001", 40001001)]
    [InlineData("  40001001\t", 40001001)]
    [InlineData("44021036", 44021036)]
    [InlineData("66022021", 66022021)]
    [InlineData("Matt.1.1", 40001001)]
    [InlineData("MATT.1.1", 40001001)]
    [InlineData("MAT.1.1", 40001001)]
    [InlineData("mat.1.1", 40001001)]
    [InlineData("Matthew.1.1", 40001001)]
    [InlineData("40.1.1", 40001001)]
    [InlineData("Matt.001.001", 40001001)]
    [InlineData("Acts.21.36", 44021036)]
    [InlineData("ACT.21.36", 44021036)]
    [InlineData("44.21.36", 44021036)]
    [InlineData("1Cor.1.1", 46001001)]
    [InlineData("1CO.1.1", 46001001)]
    [InlineData("1-Corinthians.1.1", 46001001)]
    [InlineData("1 corinthians.1.1", 46001001)]
    [InlineData("1_CORINTHIANS.1.1", 46001001)]
    [InlineData("3JN.1.14", 64001014)]
    [InlineData("Rev.22.21", 66022021)]
    [InlineData("Matt.17.20", 40017020)]
    [InlineData("Matt.17.22", 40017022)]
    [InlineData("John.8.12", 43008012)]
    public void Resolves(string input, int expectedRef)
    {
        Assert.True(VerseReference.TryResolve(input, TestContent.Snapshot, out var entry, out var problem), problem?.Detail);
        Assert.Null(problem);
        Assert.Equal(expectedRef, entry.Ref);
        Assert.Equal(expectedRef.ToString("D8"), entry.CanonicalRef);
    }

    [Theory]
    // Neither pattern
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("4000100")]
    [InlineData("400010011")]
    [InlineData("Matt.1")]
    [InlineData("Matt.1.1.1")]
    [InlineData("Matt 1:1")]
    [InlineData("Matt.a.1")]
    [InlineData("Matt.1.1000")]
    [InlineData("Matt.-1.1")]
    [InlineData(".1.1")]
    [InlineData("٤٠٠٠١٠٠١")] // Arabic-Indic digits are not accepted
    [InlineData("Matt.１.1")] // nor full-width ones
    // Chapter or verse 0
    [InlineData("Matt.0.1")]
    [InlineData("Matt.1.0")]
    [InlineData("40000001")]
    [InlineData("40001000")]
    // More than 40 characters (after trimming)
    [InlineData("Aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.1.1")] // 41
    public void InvalidReference(string? input)
        => AssertProblem(input, "invalid-reference", 400);

    [Theory]
    [InlineData("39001001")]
    [InlineData("67001001")]
    [InlineData("00001001")]
    [InlineData("Jub.1.1")]
    [InlineData("Jn.1.1")] // further abbreviations are not accepted
    [InlineData("39.1.1")]
    [InlineData("Aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.1.1")] // exactly 40 characters: well-formed
    public void BookNotFound(string input) => AssertProblem(input, "book-not-found", 404);

    [Theory]
    [InlineData("Matt.29.1")]
    [InlineData("40029001")]
    [InlineData("3JN.2.1")]
    [InlineData("Matt.999.1")]
    public void ChapterNotFound(string input) => AssertProblem(input, "chapter-not-found", 404);

    [Theory]
    [InlineData("Matt.1.26")]
    [InlineData("Matt.17.28")]
    [InlineData("66022022")]
    public void VerseNotFound(string input) => AssertProblem(input, "verse-not-found", 404);

    [Theory]
    [InlineData("Matt.17.21")]
    [InlineData("40017021")]
    [InlineData("John.8.1")]
    [InlineData("JHN.8.11")]
    public void VerseOmitted(string input) => AssertProblem(input, "verse-omitted", 404);

    [Fact]
    public void OmittedDetailNamesTheEdition()
    {
        VerseReference.TryResolve("Matt.17.21", TestContent.Snapshot, out _, out var problem);
        Assert.Equal("Matthew 17:21 is not part of the Statistical Restoration text.", problem!.Detail);
        Assert.Equal("Matt.17.21", problem.Extensions!["reference"]);
    }

    [Fact]
    public void ParseIsSyntaxOnly()
    {
        Assert.True(VerseReference.TryParse("Jub.3.4", out var r, out _));
        Assert.Equal(new VerseReference("Jub", 3, 4), r);
        Assert.True(VerseReference.TryParse("05001002", out r, out _));
        Assert.Equal(new VerseReference("5", 1, 2), r);
    }

    private static void AssertProblem(string? input, string type, int status)
    {
        Assert.False(VerseReference.TryResolve(input, TestContent.Snapshot, out _, out var problem));
        Assert.NotNull(problem);
        Assert.Equal(type, problem.Type);
        Assert.Equal(status, problem.Status);
    }
}
