namespace LearnGreekAPI.Models.Data.Content;

/// <summary>One content version: 1 for the first seed, then +1 per edit transaction or re-seed.</summary>
public class ContentRelease
{
    public int Version { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary><c>seed</c> or <c>edit</c>.</summary>
    public string Kind { get; set; } = string.Empty;
    public string? Note { get; set; }
}
