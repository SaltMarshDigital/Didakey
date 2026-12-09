using LearnGreekAPI.Content.Api;
using LearnGreekAPI.Content.Dtos;
using LearnGreekAPI.Content.Queries;
using Microsoft.AspNetCore.Mvc;

namespace LearnGreekAPI.Controllers.Content;

[Route("api/v1/verses")]
public sealed class VersesController(VerseQueries verses) : ContentControllerBase
{
    /// <summary>The most verse references <c>exclude</c> may list (content-api.md 4.5).</summary>
    public const int MaxExclude = 100;

    /// <summary>Highest chapter number any book could have; larger values are invalid rather than "no match".</summary>
    private const int MaxChapter = 999;

    private const int MaxWords = 200;

    /// <summary>
    /// A random verse (content-api.md 4.5, 5.8), picked in memory from the verse index. Never cached:
    /// <c>Cache-Control: no-store</c>, no <c>ETag</c>.
    /// </summary>
    [HttpGet("random")]
    [ContentCache(ContentAreaIds.Text, ContentAreaIds.Grammar, Cacheable = false)]
    [ProducesResponseType<RandomVerseResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetRandom(CancellationToken ct)
    {
        var query = Request.Query;
        var errors = new Dictionary<string, string[]>();

        if (!ContentQueryParameters.TryParseInclude(query["include"], out var withWords, out _))
        {
            errors["include"] = ["include must be 'words' or 'text', given once."];
        }

        var books = new HashSet<short>();
        foreach (var alias in ContentQueryParameters.SplitRepeatable(query["book"]))
        {
            if (Snapshot.Books.TryFind(alias, out var book))
            {
                books.Add(book.Id);
            }
            else
            {
                errors["book"] = [$"'{alias}' is not a New Testament book. Use its id (40), USFM code (MAT), OSIS code (Matt) or English name."];
            }
        }

        if (!ContentQueryParameters.TryParseInt(query["chapter"], "chapter", 1, MaxChapter, out var chapter, out var error))
        {
            errors["chapter"] = [error!];
        }
        else if (chapter is not null && books.Count != 1)
        {
            errors["chapter"] = ["chapter needs exactly one book."];
        }

        if (!ContentQueryParameters.TryParseInt(query["minWords"], "minWords", 1, MaxWords, out var minWords, out error))
        {
            errors["minWords"] = [error!];
        }

        if (!ContentQueryParameters.TryParseInt(query["maxWords"], "maxWords", 1, MaxWords, out var maxWords, out error))
        {
            errors["maxWords"] = [error!];
        }
        else if (minWords is not null && maxWords is not null && minWords > maxWords)
        {
            errors["maxWords"] = ["maxWords must not be less than minWords."];
        }

        var excludeValues = ContentQueryParameters.SplitRepeatable(query["exclude"]);
        var exclude = new HashSet<int>();
        if (excludeValues.Count > MaxExclude)
        {
            errors["exclude"] = [$"exclude lists at most {MaxExclude} references."];
        }
        else
        {
            foreach (var value in excludeValues)
            {
                // Malformed → 400. Well-formed but not a verse of this edition → nothing to exclude.
                if (!VerseReference.TryParse(value, out _, out _))
                {
                    errors["exclude"] = [$"'{value}' is not a verse reference. Use 8 digits (40001001) or book.chapter.verse (Matt.1.1)."];
                }
                else if (VerseReference.TryResolve(value, Snapshot, out var excluded, out _))
                {
                    exclude.Add(excluded.Ref);
                }
            }
        }

        if (errors.Count > 0)
        {
            return Problem(ContentProblems.InvalidParameters(errors));
        }

        var filters = new RandomVerseFilters(books.Count > 0 ? books : null, chapter, minWords, maxWords);
        var picked = RandomVerseSelection.Pick(Snapshot.Verses, filters, exclude, Random.Shared);
        if (picked is null)
        {
            return Problem(ContentProblems.NoMatchingVerse("No verse of this edition matches the filters."));
        }

        var (entry, excludeIgnored) = picked.Value;

        var verse = await verses.GetAsync(entry, withWords, Snapshot, ct);
        return Ok(new RandomVerseResponse(ContentVersion, excludeIgnored, verse));
    }

    /// <summary>
    /// One verse with its words (content-api.md 4.4). <c>reference</c> is 8 digits (<c>40001001</c>) or
    /// <c>book.chapter.verse</c> with any book alias (<c>Matt.1.1</c>); the response's <c>ref</c> is always 8 digits.
    /// </summary>
    [HttpGet("{reference}")]
    [ContentCache(ContentAreaIds.Text, ContentAreaIds.Grammar)]
    [ProducesResponseType<VerseResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetByReference(string reference, CancellationToken ct)
    {
        if (!ContentQueryParameters.TryParseInclude(Request.Query["include"], out var withWords, out var bad))
        {
            return Problem(bad!);
        }

        if (!VerseReference.TryResolve(reference, Snapshot, out var entry, out var notFound))
        {
            return Problem(notFound!);
        }

        var verse = await verses.GetAsync(entry, withWords, Snapshot, ct);
        return Ok(new VerseResponse(ContentVersion, verse));
    }
}
