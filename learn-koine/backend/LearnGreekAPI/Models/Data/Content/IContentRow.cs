namespace LearnGreekAPI.Models.Data.Content;

/// <summary>
/// Columns every content table carries (content-schema.md section 2.4):
/// creation and last-change times, and the content version of the last change
/// (<see cref="ContentRelease.Version"/>), for incremental sync later.
/// </summary>
public interface IContentRow
{
    DateTime CreatedAt { get; set; }
    DateTime UpdatedAt { get; set; }
    int UpdatedInVersion { get; set; }
}
