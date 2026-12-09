namespace LearnGreekAPI.Models.Data.Content;

public class ParadigmCell : IContentRow
{
    public string ParadigmId { get; set; } = string.Empty;
    public string RowKey { get; set; } = string.Empty;
    public string ColumnKey { get; set; } = string.Empty;

    /// <summary>Plain form, e.g. <c>ἔλυσα</c>.</summary>
    public string Form { get; set; } = string.Empty;

    /// <summary>JSON array (stored as <c>jsonb</c>) of <c>{"type","text"}</c> segments; types <c>augment</c>, <c>reduplication</c>, <c>stem</c>, <c>ending</c>.</summary>
    public string Segments { get; set; } = "[]";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public int UpdatedInVersion { get; set; }

    public Paradigm Paradigm { get; set; } = null!;
}
