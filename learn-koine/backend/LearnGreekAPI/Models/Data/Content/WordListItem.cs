namespace LearnGreekAPI.Models.Data.Content;

public class WordListItem : IContentRow
{
    public int Id { get; set; }
    public string WordListId { get; set; } = string.Empty;

    /// <summary>Form as in the source file, NFC (<c>Διὰ</c>, <c>διʼ</c>).</summary>
    public string Text { get; set; } = string.Empty;
    public string MatchKey { get; set; } = string.Empty;

    /// <summary>Quiz gloss, e.g. <c>through/because of</c>.</summary>
    public string? Gloss { get; set; }

    public int? ParsingId { get; set; }

    /// <summary>List-specific JSON (stored as <c>jsonb</c>), e.g. the article's case/number/gender object.</summary>
    public string? Data { get; set; }

    public int SortOrder { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public int UpdatedInVersion { get; set; }

    public WordList WordList { get; set; } = null!;
    public Parsing? Parsing { get; set; }
}
