namespace LearnGreekAPI.Models.Data.Content;

/// <summary>A New Testament book. The key is the legacy code: 40 = Matthew … 66 = Revelation.</summary>
public class Book : IContentRow
{
    public short Id { get; set; }
    public string UsfmCode { get; set; } = string.Empty;
    public string OsisCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string GreekTitle { get; set; } = string.Empty;
    public string GreekShortTitle { get; set; } = string.Empty;
    public short SortOrder { get; set; }
    public short ChapterCount { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public int UpdatedInVersion { get; set; }
}
