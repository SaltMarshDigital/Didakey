namespace LearnGreekAPI.Models.Data.Content;

/// <summary>Append-only log of content corrections (content-schema.md section 3).</summary>
public class ContentEdit
{
    public long Id { get; set; }

    /// <summary>The <see cref="ContentRelease.Version"/> this edit produced.</summary>
    public int ContentVersion { get; set; }

    public string TableName { get; set; } = string.Empty;

    /// <summary>Primary key as text, so int, bigint and text keys all fit.</summary>
    public string RowId { get; set; } = string.Empty;

    /// <summary><c>update</c>, <c>insert</c> or <c>delete</c>.</summary>
    public string Operation { get; set; } = string.Empty;

    /// <summary>Null for insert and delete.</summary>
    public string? ColumnName { get; set; }

    /// <summary>JSON value before (whole row for delete), stored as <c>jsonb</c>.</summary>
    public string? OldValue { get; set; }

    /// <summary>JSON value after (whole row for insert), stored as <c>jsonb</c>.</summary>
    public string? NewValue { get; set; }

    public Guid? EditedByUserId { get; set; }
    public DateTime EditedAt { get; set; } = DateTime.UtcNow;
    public string Reason { get; set; } = string.Empty;
    public long? RevertsEditId { get; set; }

    public ContentRelease Release { get; set; } = null!;
    public User? EditedByUser { get; set; }
    public ContentEdit? RevertsEdit { get; set; }
}
