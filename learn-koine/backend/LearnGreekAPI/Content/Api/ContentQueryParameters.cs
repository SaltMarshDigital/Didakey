using System.Globalization;
using Microsoft.Extensions.Primitives;

namespace LearnGreekAPI.Content.Api;

/// <summary>
/// Parsing of content query parameters (content-api.md section 3): enumerations are trimmed and
/// case-insensitive, repeatable parameters accept repetition and commas, integers are invariant digits with no
/// sign. Every failure is a <c>invalid-parameter</c> problem naming the parameter.
/// </summary>
public static class ContentQueryParameters
{
    public const string IncludeWords = "words";
    public const string IncludeText = "text";

    /// <summary><c>include</c>: <c>words</c> (default) or <c>text</c>. Repeated → invalid.</summary>
    public static bool TryParseInclude(StringValues raw, out bool withWords, out ContentProblem? problem)
    {
        withWords = true;
        problem = null;
        if (raw.Count == 0)
        {
            return true;
        }

        var value = raw.Count == 1 ? raw[0]?.Trim().ToLowerInvariant() : null;
        switch (value)
        {
            case IncludeWords:
                return true;
            case IncludeText:
                withWords = false;
                return true;
            default:
                problem = ContentProblems.InvalidParameter("include", "include must be 'words' or 'text', given once.");
                return false;
        }
    }

    /// <summary>
    /// The values of a repeatable parameter: every occurrence split on commas, trimmed, empty parts dropped
    /// (<c>book=MAT&amp;book=JHN</c> and <c>book=MAT,JHN</c> are the same).
    /// </summary>
    public static IReadOnlyList<string> SplitRepeatable(StringValues raw)
    {
        var values = new List<string>();
        foreach (var occurrence in raw)
        {
            if (occurrence is null)
            {
                continue;
            }

            foreach (var part in occurrence.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                values.Add(part);
            }
        }

        return values;
    }

    /// <summary>
    /// An optional integer in <c>[min, max]</c>: invariant digits, no sign, given once. Absent → valid, null.
    /// On failure <paramref name="error"/> is the message for the <c>errors</c> object.
    /// </summary>
    public static bool TryParseInt(StringValues raw, string name, int min, int max, out int? value, out string? error)
    {
        value = null;
        error = null;
        if (raw.Count == 0)
        {
            return true;
        }

        var text = raw.Count == 1 ? raw[0]?.Trim() : null;
        if (text is not { Length: > 0 and <= 10 } || !text.All(char.IsAsciiDigit)
            || !int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            || parsed < min || parsed > max)
        {
            error = $"{name} must be a whole number from {min} to {max}, given once.";
            return false;
        }

        value = parsed;
        return true;
    }
}
