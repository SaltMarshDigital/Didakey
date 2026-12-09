namespace LearnGreekAPI.Models.Data.Content;

public class VocabularyDeckEntry : IContentRow
{
    public string DeckId { get; set; } = string.Empty;
    public int EntryId { get; set; }

    /// <summary>Occurrences in the deck's book (book decks only).</summary>
    public int? BookFrequency { get; set; }

    public int SortOrder { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public int UpdatedInVersion { get; set; }

    public VocabularyDeck Deck { get; set; } = null!;
    public VocabularyEntry Entry { get; set; } = null!;
}
