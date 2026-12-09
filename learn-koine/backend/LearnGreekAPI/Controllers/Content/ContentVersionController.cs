using LearnGreekAPI.Content.Api;
using LearnGreekAPI.Content.Dtos;
using Microsoft.AspNetCore.Mvc;

namespace LearnGreekAPI.Controllers.Content;

[Route("api/v1/content")]
public sealed class ContentVersionController : ContentControllerBase
{
    /// <summary>The content versions per area and the sources' attribution (content-api.md 4.1). No database query.</summary>
    [HttpGet("version")]
    [ContentCache(ContentAreaIds.All, MaxAgeSeconds = 60)]
    [ProducesResponseType<ContentVersionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public IActionResult Get()
        => Ok(new ContentVersionResponse(ContentVersion, AreaVersionsDto.From(Snapshot), ContentAttribution.All));
}
