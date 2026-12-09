namespace LearnGreekAPI.Models.Data.Content;

public class VocabularyEntry : IContentRow
{
    public int Id { get; set; }

    /// <summary>Exactly as today (<c>αὐτός, -ή, -ό</c>), NFC. Stable: saved deck progress refers to it.</summary>
    public string Headword { get; set; } = string.Empty;

    /// <summary>Key of the first comma-separated part of <see cref="Headword"/>.</summary>
    public string MatchKey { get; set; } = string.Empty;

    /// <summary>Key of the first comma-separated part of <see cref="Headword"/>.</summary>
    public string FoldKey { get; set; } = string.Empty;

    public string Gloss { get; set; } = string.Empty;

    /// <summary>NT frequency from the curated list (not recomputed).</summary>
    public int Frequency { get; set; }

    public int? LemmaId { get; set; }
    public int SortOrder { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public int UpdatedInVersion { get; set; }

    public Lemma? Lemma { get; set; }
}
