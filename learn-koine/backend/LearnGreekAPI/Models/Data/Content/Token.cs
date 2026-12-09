namespace LearnGreekAPI.Models.Data.Content;

/// <summary>One word in one verse, pointing at its analysis in that verse.</summary>
public class Token : IContentRow
{
    public long Id { get; set; }
    public int VerseId { get; set; }

    /// <summary>1-based word order in the verse.</summary>
    public short Position { get; set; }

    /// <summary>Spelling in this verse, NFC, with <c>ʼ</c> (U+02BC) if elided; no other punctuation.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Marks before the word, such as <c>˚</c>, <c>“</c> or <c>(</c>.</summary>
    public string Prefix { get; set; } = string.Empty;

    /// <summary>Punctuation after the word, such as <c>,</c>, <c>·</c> or <c>.”</c>.</summary>
    public string Suffix { get; set; } = string.Empty;

    public int WordFormId { get; set; }

    /// <summary>Rare per-word gloss override.</summary>
    public string? Gloss { get; set; }

    /// <summary>The USFM <c>x-morph</c>, untouched.</summary>
    public string SourceMorph { get; set; } = string.Empty;

    /// <summary>The USFM <c>x-strong</c>, untouched.</summary>
    public string SourceStrong { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public int UpdatedInVersion { get; set; }

    public Verse Verse { get; set; } = null!;
    public WordForm WordForm { get; set; } = null!;
}
