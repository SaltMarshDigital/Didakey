using LearnGreekAPI.Content.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LearnGreekAPI.Controllers.Content;

/// <summary>
/// Base of every content controller (content-api.md 7.2): public, rate-limited by the <c>content</c> policy,
/// <c>PublicContent</c> CORS, JSON. Each action also carries <c>[ContentCache(areas)]</c>, which supplies
/// <see cref="Snapshot"/> and <see cref="ContentVersion"/>.
/// </summary>
[ApiController]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.Content)]
[EnableCors(CorsPolicies.PublicContent)]
[ApiExplorerSettings(GroupName = "content-v1")]
[Produces("application/json")]
public abstract class ContentControllerBase : ControllerBase
{
    /// <summary>The snapshot this request started with. Set by <c>[ContentCache]</c> before the action runs.</summary>
    protected ContentSnapshot Snapshot => HttpContext.GetContentSnapshot();

    /// <summary>The highest version of the areas named in the action's <c>[ContentCache]</c>; first field of every body.</summary>
    protected int ContentVersion => HttpContext.GetContentVersion();

    /// <summary>An error response as <c>application/problem+json</c> with a stable <c>type</c> slug.</summary>
    protected IActionResult Problem(ContentProblem problem) => ContentProblems.ToResult(problem);
}
