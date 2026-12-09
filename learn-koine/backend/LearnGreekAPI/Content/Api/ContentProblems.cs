using System.Diagnostics;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace LearnGreekAPI.Content.Api;

/// <summary>The stable <c>type</c> slugs of content API errors (content-api.md 10.5). Never renamed; new ones may be added.</summary>
public static class ContentProblemTypes
{
    public const string InvalidParameter = "invalid-parameter";
    public const string InvalidReference = "invalid-reference";
    public const string BookNotFound = "book-not-found";
    public const string ChapterNotFound = "chapter-not-found";
    public const string VerseNotFound = "verse-not-found";
    public const string VerseOmitted = "verse-omitted";
    public const string NotFound = "not-found";
    public const string MethodNotAllowed = "method-not-allowed";
    public const string RateLimited = "rate-limited";
    public const string ContentUnavailable = "content-unavailable";
    public const string InternalError = "internal-error";
    public const string WordListNotFound = "word-list-not-found";
    public const string NoMatchingVerse = "no-matching-verse";
}

/// <summary>One content API error, written as <c>application/problem+json</c> by <see cref="ContentProblems.WriteAsync"/>.</summary>
public sealed record ContentProblem(
    int Status,
    string Type,
    string Title,
    string? Detail = null,
    IReadOnlyDictionary<string, object?>? Extensions = null);

/// <summary>Factories for every content API error, and the one place that writes them.</summary>
public static class ContentProblems
{
    public const string ContentType = "application/problem+json";

    /// <summary>Writes Greek and other non-ASCII text unescaped (content-api.md 10.7); HTML-sensitive characters stay escaped.</summary>
    public static readonly JavaScriptEncoder JsonEncoder = JavaScriptEncoder.Create(UnicodeRanges.All);

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web) { Encoder = JsonEncoder };

    public static ContentProblem InvalidParameter(string parameter, string message)
        => InvalidParameters(new Dictionary<string, string[]> { [parameter] = [message] });

    public static ContentProblem InvalidParameters(IReadOnlyDictionary<string, string[]> errors)
        => new(400, ContentProblemTypes.InvalidParameter, "Invalid parameter",
            "One or more parameters are not valid; see errors.",
            new Dictionary<string, object?> { ["errors"] = errors });

    public static ContentProblem InvalidReference(string? reference, string detail)
        => new(400, ContentProblemTypes.InvalidReference, "Invalid verse reference", detail, ReferenceExtension(reference));

    public static ContentProblem BookNotFound(string? reference, string detail)
        => new(404, ContentProblemTypes.BookNotFound, "Book not found", detail, ReferenceExtension(reference));

    public static ContentProblem ChapterNotFound(string? reference, string detail)
        => new(404, ContentProblemTypes.ChapterNotFound, "Chapter not found", detail, ReferenceExtension(reference));

    public static ContentProblem VerseNotFound(string? reference, string detail)
        => new(404, ContentProblemTypes.VerseNotFound, "Verse not found", detail, ReferenceExtension(reference));

    public static ContentProblem VerseOmitted(string? reference, string detail)
        => new(404, ContentProblemTypes.VerseOmitted, "Verse not in this edition", detail, ReferenceExtension(reference));

    public static ContentProblem NotFound(string path)
        => new(404, ContentProblemTypes.NotFound, "Not found", $"There is no content endpoint at {path}.");

    public static ContentProblem MethodNotAllowed(string method)
        => new(405, ContentProblemTypes.MethodNotAllowed, "Method not allowed",
            $"The content API is read-only: use GET, not {method}.");

    public static ContentProblem RateLimited(string detail)
        => new(429, ContentProblemTypes.RateLimited, "Too many requests", detail);

    public static ContentProblem ContentUnavailable()
        => new(503, ContentProblemTypes.ContentUnavailable, "Content unavailable",
            "The content database has not been seeded or cannot be reached. Try again later.");

    public static ContentProblem InternalError()
        => new(500, ContentProblemTypes.InternalError, "Internal error", "An unexpected error occurred.");

    /// <summary>An MVC result for a problem; content controllers return it through <c>ContentControllerBase.Problem</c>.</summary>
    public static IActionResult ToResult(ContentProblem problem) => new ContentProblemResult(problem);

    /// <summary>
    /// Writes the problem as <c>application/problem+json</c> with <c>Cache-Control: no-store</c>. Used by results,
    /// filters and middleware alike, so every error under <c>/api/v1</c> has the same shape.
    /// </summary>
    public static async Task WriteAsync(HttpContext context, ContentProblem problem)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        var details = new ProblemDetails
        {
            Type = problem.Type,
            Title = problem.Title,
            Status = problem.Status,
            Detail = problem.Detail,
            Instance = context.Request.Path.Value,
        };
        if (problem.Extensions is not null)
        {
            foreach (var (key, value) in problem.Extensions)
            {
                details.Extensions[key] = value;
            }
        }

        details.Extensions["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier;

        context.Response.StatusCode = problem.Status;
        context.Response.ContentType = ContentType;
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.ETag = default;
        await JsonSerializer.SerializeAsync(context.Response.Body, details, SerializerOptions, context.RequestAborted);
    }

    public static ContentProblem WordListNotFound(string id)
        => new(404, ContentProblemTypes.WordListNotFound, "Word list not found", $"There is no word list with id {id}.",
            new Dictionary<string, object?> { ["id"] = id });

    public static ContentProblem NoMatchingVerse(string detail)
        => new(404, ContentProblemTypes.NoMatchingVerse, "No matching verse", detail);

    private static Dictionary<string, object?> ReferenceExtension(string? reference)
        => new() { ["reference"] = reference };
}

/// <summary>An action result that writes a <see cref="ContentProblem"/>.</summary>
public sealed class ContentProblemResult(ContentProblem problem) : IActionResult, IStatusCodeActionResult
{
    public ContentProblem Problem { get; } = problem;

    public int? StatusCode => Problem.Status;

    public Task ExecuteResultAsync(ActionContext context) => ContentProblems.WriteAsync(context.HttpContext, Problem);
}
