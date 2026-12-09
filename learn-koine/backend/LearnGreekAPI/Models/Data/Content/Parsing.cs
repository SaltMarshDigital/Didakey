namespace LearnGreekAPI.Models.Data.Content;

/// <summary>One distinct grammatical analysis, shared by every form that has it.</summary>
public class Parsing : IContentRow
{
    public int Id { get; set; }

    /// <summary>Robinson-style code, e.g. <c>V-2AAI-3S</c>.</summary>
    public string Code { get; set; } = string.Empty;

    public string PartOfSpeech { get; set; } = string.Empty;
    public string? Subtype { get; set; }
    public string? Tense { get; set; }
    public bool IsSecondForm { get; set; }
    public string? Voice { get; set; }
    public bool IsDeponent { get; set; }
    public string? Mood { get; set; }
    public short? Person { get; set; }
    public string[]? Cases { get; set; }
    public string? Number { get; set; }
    public string[]? Genders { get; set; }

    /// <summary>English description generated from the columns.</summary>
    public string Description { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public int UpdatedInVersion { get; set; }
}
