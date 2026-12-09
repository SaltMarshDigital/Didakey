using LearnGreekAPI.Content.Api;

namespace LearnGreekAPI.Tests.Content.Api;

/// <summary>Plan item C3.1: book aliases (content-api.md 5.7).</summary>
public class BookAliasesTests
{
    [Fact]
    public void TheRealBooksHave108AliasesWithoutCollision()
    {
        Assert.Equal(27, TestContent.Books.Count);
        var aliases = TestContent.Books.SelectMany(b => BookAliases.AliasesOf(b).Select(a => (Key: BookAliases.Key(a), b.Id))).ToList();
        Assert.Equal(108, aliases.Count);

        // A key may repeat only within one book (Acts is both its OSIS code and its name).
        Assert.All(aliases.GroupBy(a => a.Key), g => Assert.Single(g.Select(a => a.Id).Distinct()));

        var table = BookAliases.Build(TestContent.Books); // throws on a collision
        Assert.Equal(27, table.Keys.Values.Distinct().Count());
        foreach (var book in TestContent.Books)
        {
            foreach (var alias in BookAliases.AliasesOf(book))
            {
                Assert.True(table.TryResolve(alias, out var id), alias);
                Assert.Equal(book.Id, id);
                Assert.True(table.TryResolve(alias.ToUpperInvariant(), out id), alias);
                Assert.Equal(book.Id, id);
            }
        }
    }

    [Theory]
    [InlineData("1 Corinthians", "1corinthians")]
    [InlineData(" 1-Corinthians ", "1corinthians")]
    [InlineData("1_CORINTHIANS", "1corinthians")]
    [InlineData("MAT", "mat")]
    public void Key(string alias, string expected) => Assert.Equal(expected, BookAliases.Key(alias));

    [Fact]
    public void ACollisionThrows()
    {
        BookRow[] books =
        [
            new(40, "MAT", "Matt", "Matthew", "", "", 1, 28),
            new(41, "MRK", "Mark", "Matt", "", "", 2, 16),
        ];
        Assert.Throws<InvalidOperationException>(() => BookAliases.Build(books));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Jn")]
    [InlineData("39")]
    public void UnknownAliases(string? alias)
        => Assert.False(BookAliases.Build(TestContent.Books).TryResolve(alias, out _));
}
