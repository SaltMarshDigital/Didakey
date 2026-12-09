namespace LearnGreekAPI.Models.Data.Content;

public class VocabularyDeck : IContentRow
{
    /// <summary>The id the frontend already saves, e.g. <c>general:most-common</c> or <c>book:Matthew:rare-25-49</c>.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary><c>frequency</c> or <c>book</c>.</summary>
    public string Kind { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public short? BookId { get; set; }
    public int? MinFrequency { get; set; }
    public int? MaxFrequency { get; set; }
    public short SortOrder { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public int UpdatedInVersion { get; set; }

    public Book? Book { get; set; }
    public List<VocabularyDeckEntry> Entries { get; set; } = [];
}
