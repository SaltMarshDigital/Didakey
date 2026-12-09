namespace LearnGreekAPI.Models.Data.Content;

public class Paradigm : IContentRow
{
    /// <summary>Slug, e.g. <c>aorist-active-indicative</c>.</summary>
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary><c>verb</c> now; room for <c>noun</c>, <c>article</c>, <c>pronoun</c>.</summary>
    public string Kind { get; set; } = string.Empty;

    public string? Tense { get; set; }
    public string? Voice { get; set; }
    public string? Mood { get; set; }
    public bool IsSecondForm { get; set; }
    public string ExampleLemma { get; set; } = string.Empty;
    public string RowAxis { get; set; } = string.Empty;
    public string ColumnAxis { get; set; } = string.Empty;
    public short SortOrder { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public int UpdatedInVersion { get; set; }

    public List<ParadigmCell> Cells { get; set; } = [];
}
