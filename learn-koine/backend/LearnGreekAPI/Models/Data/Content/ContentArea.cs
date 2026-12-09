namespace LearnGreekAPI.Models.Data.Content;

/// <summary>The last content version that changed anything in an area.</summary>
public class ContentArea
{
    /// <summary><c>text</c>, <c>vocabulary</c>, <c>grammar</c> or <c>all</c>.</summary>
    public string Id { get; set; } = string.Empty;
    public int Version { get; set; }
}
