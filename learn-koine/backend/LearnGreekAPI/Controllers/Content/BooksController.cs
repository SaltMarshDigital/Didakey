using LearnGreekAPI.Content.Api;
using LearnGreekAPI.Content.Dtos;
using Microsoft.AspNetCore.Mvc;

namespace LearnGreekAPI.Controllers.Content;

[Route("api/v1/books")]
public sealed class BooksController : ContentControllerBase
{
    /// <summary>The 27 books in canonical order with chapter structure (content-api.md 4.2). Served from the snapshot.</summary>
    [HttpGet]
    [ContentCache(ContentAreaIds.Text)]
    [ProducesResponseType<BooksResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public IActionResult List()
        => Ok(new BooksResponse(ContentVersion, Snapshot.Books.Books.Select(BookDto.From).ToList()));
}
