using LearnGreekAPI.Content.Api;
using Microsoft.Extensions.Primitives;

namespace LearnGreekAPI.Tests.Content.Api;

/// <summary>Plan item C3.1: the rules of the [ContentCache] filter (content-api.md 9.3).</summary>
public class ContentCacheRulesTests
{
    [Fact]
    public void ETagListsAreasInDeclaredOrderWithTheShapeRevision()
    {
        Assert.Equal("W/\"r1-text40-grammar12\"", ContentCacheRules.ETag(["text", "grammar"], TestContent.Snapshot));
        Assert.Equal("W/\"r1-grammar12-text40\"", ContentCacheRules.ETag(["grammar", "text"], TestContent.Snapshot));
        Assert.Equal("W/\"r1-all42\"", ContentCacheRules.ETag(["all"], TestContent.Snapshot));
    }

    [Theory]
    [InlineData("W/\"r1-text40\"", true)]
    [InlineData("\"r1-text40\"", true)] // weak comparison
    [InlineData("\"x\", W/\"r1-text40\"", true)]
    [InlineData("*", true)]
    [InlineData("W/\"r1-text39\"", false)]
    [InlineData("W/\"r2-text40\"", false)]
    [InlineData("r1-text40", false)] // unquoted: not a tag
    [InlineData("", false)]
    public void IfNoneMatch(string header, bool matches)
        => Assert.Equal(matches, ContentCacheRules.IfNoneMatchMatches(header, "W/\"r1-text40\""));

    [Fact]
    public void IfNoneMatchAbsent() => Assert.False(ContentCacheRules.IfNoneMatchMatches(StringValues.Empty, "W/\"r1-text40\""));

    [Theory]
    [InlineData("42", 42)]
    [InlineData("0", 0)]
    [InlineData("007", 7)]
    [InlineData("2147483647", int.MaxValue)]
    public void VValid(string raw, int expected)
    {
        Assert.True(ContentCacheRules.TryParseV(raw, out var v));
        Assert.Equal(expected, v);
    }

    [Theory]
    [InlineData("")]
    [InlineData("-1")]
    [InlineData("+1")]
    [InlineData(" 1")]
    [InlineData("1.0")]
    [InlineData("1e3")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    [InlineData("٤٢")]
    public void VInvalid(string raw) => Assert.False(ContentCacheRules.TryParseV(raw, out _));

    [Fact]
    public void VAbsentOrRepeated()
    {
        Assert.True(ContentCacheRules.TryParseV(StringValues.Empty, out var v));
        Assert.Null(v);
        Assert.False(ContentCacheRules.TryParseV(new StringValues(["1", "2"]), out _));
    }

    [Theory]
    [InlineData(40, 40, 300, "public, max-age=31536000, immutable")]
    [InlineData(39, 40, 300, "public, max-age=300, stale-while-revalidate=86400")]
    [InlineData(41, 40, 300, "public, max-age=300, stale-while-revalidate=86400")]
    [InlineData(null, 40, 60, "public, max-age=60, stale-while-revalidate=86400")]
    public void CacheControl(int? v, int version, int maxAge, string expected)
        => Assert.Equal(expected, ContentCacheRules.CacheControl(v, version, maxAge));
}
