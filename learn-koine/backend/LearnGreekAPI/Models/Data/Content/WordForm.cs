namespace LearnGreekAPI.Models.Data.Content;

/// <summary>One analysis of one spelling: (spelling, lemma, parsing).</summary>
public class WordForm : IContentRow
{
    public int Id { get; set; }
    public string Text { get; set; } = string.Empty;
    public string MatchKey { get; set; } = string.Empty;
    public string FoldKey { get; set; } = string.Empty;
    public int LemmaId { get; set; }
    public int ParsingId { get; set; }

    /// <summary>Only when it differs from the lemma's gloss.</summary>
    public string? Gloss { get; set; }

    /// <summary>Tokens pointing here; 0 for lexicon-only forms.</summary>
    public int Frequency { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public int UpdatedInVersion { get; set; }

    public Lemma Lemma { get; set; } = null!;
    public Parsing Parsing { get; set; } = null!;
}
