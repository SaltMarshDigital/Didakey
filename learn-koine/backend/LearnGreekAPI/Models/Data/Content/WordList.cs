namespace LearnGreekAPI.Models.Data.Content;

/// <summary>A grammar reference list: articles, pronouns, prepositions, conjunctions, adverbs, interjections.</summary>
public class WordList : IContentRow
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    /// <summary><c>quiz-gloss</c> or <c>reference</c>.</summary>
    public string Purpose { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public int UpdatedInVersion { get; set; }

    public List<WordListItem> Items { get; set; } = [];
}
