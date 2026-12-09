namespace LearnGreekAPI.Content.Api;

/// <summary>
/// The revision of every content response shape, part of each <c>ETag</c> (content-api.md 9.3).
/// Bump it in any pull request that adds, removes or changes a field of a content response, so that
/// copies cached under the old shape are revalidated.
/// </summary>
public static class ContentApiShape
{
    public const int ShapeRevision = 1;
}

/// <summary>The content areas (<c>ContentAreas.Id</c>), as in <see cref="ContentVocabulary.AreaIds"/>.</summary>
public static class ContentAreaIds
{
    public const string Text = "text";
    public const string Vocabulary = "vocabulary";
    public const string Grammar = "grammar";
    public const string All = "all";
}
