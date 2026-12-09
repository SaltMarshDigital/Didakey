using LearnGreekAPI.Content.Api;
using LearnGreekAPI.Content.Dtos;
using LearnGreekAPI.Content.Queries;
using Microsoft.AspNetCore.Mvc;

namespace LearnGreekAPI.Controllers.Content;

[Route("api/v1/grammar")]
public sealed class GrammarController(WordListQueries wordLists) : ContentControllerBase
{
    /// <summary>The grammar word lists with their item counts (content-api.md 4.6).</summary>
    [HttpGet("word-lists")]
    [ContentCache(ContentAreaIds.Grammar)]
    [ProducesResponseType<WordListsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ListWordLists(CancellationToken ct)
        => Ok(new WordListsResponse(ContentVersion, await wordLists.ListAsync(ct)));

    /// <summary>One word list with all its items in <c>SortOrder</c>, no paging (content-api.md 4.7).</summary>
    [HttpGet("word-lists/{id}")]
    [ContentCache(ContentAreaIds.Grammar)]
    [ProducesResponseType<WordListResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetWordList(string id, CancellationToken ct)
    {
        if (!IsWordListId(id))
        {
            return Problem(ContentProblems.InvalidParameter("id", "A word list id is 1 to 40 lower-case letters a-z and hyphens."));
        }

        var list = await wordLists.GetAsync(id, ContentVersion, ct);
        return list is null ? Problem(ContentProblems.WordListNotFound(id)) : Ok(list);
    }

    /// <summary><c>^[a-z-]{1,40}$</c> (content-api.md 4.7).</summary>
    internal static bool IsWordListId(string? id)
        => id is { Length: >= 1 and <= 40 } && id.All(c => c is (>= 'a' and <= 'z') or '-');
}
