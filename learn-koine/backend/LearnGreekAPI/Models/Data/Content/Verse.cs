namespace LearnGreekAPI.Models.Data.Content;

public class Verse : IContentRow
{
    public int Id { get; set; }
    public short BookId { get; set; }
    public short Chapter { get; set; }
    public short VerseNumber { get; set; }

    /// <summary><c>BookId * 1000000 + Chapter * 1000 + VerseNumber</c>, e.g. 44021036.</summary>
    public int Ref { get; set; }

    /// <summary>Display text rebuilt from the tokens (prefix + text + suffix, space-separated).</summary>
    public string Text { get; set; } = string.Empty;
    public short TokenCount { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public int UpdatedInVersion { get; set; }

    public Book Book { get; set; } = null!;

    /// <summary>Computes <see cref="Ref"/> from its parts.</summary>
    public static int ComputeRef(int bookId, int chapter, int verseNumber)
        => bookId * 1_000_000 + chapter * 1_000 + verseNumber;
}
