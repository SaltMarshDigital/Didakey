using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;

namespace LearnGreekAPI.Content.Api;

/// <summary>
/// Put on every content action (content-api.md 9.3). Before the action: loads the snapshot (none → 503
/// <c>content-unavailable</c>), stores it and the response's content version for
/// <c>ContentControllerBase</c>, and answers a matching <c>If-None-Match</c> with 304 without running the
/// action (so without a database query). After the action: <c>ETag</c>, <c>Cache-Control</c> and <c>Vary</c> on 2xx,
/// <c>no-store</c> on errors.
/// </summary>
/// <param name="areas">The content areas the response depends on, in the order they appear in the <c>ETag</c>.</param>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class ContentCacheAttribute(params string[] areas) : Attribute, IFilterFactory, IOrderedFilter
{
    public IReadOnlyList<string> Areas { get; } = areas.Length > 0
        ? areas
        : throw new ArgumentException("A content response depends on at least one area.", nameof(areas));

    /// <summary>False for random endpoints: <c>Cache-Control: no-store</c>, no <c>ETag</c>, <c>If-None-Match</c> ignored.</summary>
    public bool Cacheable { get; set; } = true;

    /// <summary><c>max-age</c> of the default <c>Cache-Control</c>.</summary>
    public int MaxAgeSeconds { get; set; } = 300;

    /// <summary>Before <c>[ApiController]</c>'s model-state filter (-2000), so 503 and 304 come first.</summary>
    public int Order => -3000;

    public bool IsReusable => true;

    public IFilterMetadata CreateInstance(IServiceProvider serviceProvider)
        => new ContentCacheFilter(serviceProvider.GetRequiredService<ContentSnapshotStore>(), this);
}

internal sealed class ContentCacheFilter(ContentSnapshotStore store, ContentCacheAttribute options) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var http = context.HttpContext;
        var headers = http.Response.Headers;

        var snapshot = await store.GetAsync(http.RequestAborted);
        if (snapshot is null)
        {
            context.Result = ContentProblems.ToResult(ContentProblems.ContentUnavailable());
            return;
        }

        var version = snapshot.VersionOf(options.Areas);
        http.SetContentSnapshot(snapshot, version);

        if (!options.Cacheable)
        {
            headers.CacheControl = ContentCacheRules.NoStore;
            await next();
            return;
        }

        var etag = ContentCacheRules.ETag(options.Areas, snapshot);
        var validV = ContentCacheRules.TryParseV(http.Request.Query["v"], out var v);
        var cacheControl = ContentCacheRules.CacheControl(validV ? v : null, version, options.MaxAgeSeconds);

        if (ContentCacheRules.IfNoneMatchMatches(http.Request.Headers.IfNoneMatch, etag))
        {
            headers.ETag = etag;
            headers.CacheControl = cacheControl;
            headers.Vary = HeaderNames.AcceptEncoding;
            context.Result = new StatusCodeResult(StatusCodes.Status304NotModified);
            return;
        }

        if (!validV)
        {
            context.Result = ContentProblems.ToResult(ContentProblems.InvalidParameter("v",
                "v must be a content version: a whole number such as 42, with no sign."));
            return;
        }

        var executed = await next();
        if (executed.Exception is not null && !executed.ExceptionHandled)
        {
            return;
        }

        var status = (executed.Result as IStatusCodeActionResult)?.StatusCode ?? StatusCodes.Status200OK;
        if (status is >= 200 and < 300)
        {
            headers.ETag = etag;
            headers.CacheControl = cacheControl;
            headers.Vary = HeaderNames.AcceptEncoding; // also when this response is not compressed
        }
        else
        {
            headers.ETag = default;
            headers.CacheControl = ContentCacheRules.NoStore;
        }
    }
}

/// <summary>The pure rules behind <see cref="ContentCacheAttribute"/>, unit-tested on their own.</summary>
public static class ContentCacheRules
{
    public const string NoStore = "no-store";
    public const string Immutable = "public, max-age=31536000, immutable";

    /// <summary><c>W/"r{shape}-{area}{version}-…"</c>, areas in the declared order: <c>W/"r1-text40-grammar12"</c>.</summary>
    public static string ETag(IEnumerable<string> areas, ContentSnapshot snapshot)
        => "W/\"r" + ContentApiShape.ShapeRevision.ToString(CultureInfo.InvariantCulture)
           + string.Concat(areas.Select(a => "-" + a + snapshot.AreaVersions.GetValueOrDefault(a).ToString(CultureInfo.InvariantCulture)))
           + "\"";

    /// <summary>Weak comparison against every tag in the header (a list, or <c>*</c>).</summary>
    public static bool IfNoneMatchMatches(StringValues ifNoneMatch, string etag)
    {
        if (StringValues.IsNullOrEmpty(ifNoneMatch)
            || !EntityTagHeaderValue.TryParseList(ifNoneMatch, out var tags))
        {
            return false;
        }

        var ours = EntityTagHeaderValue.Parse(etag);
        return tags.Any(t => t.Equals(EntityTagHeaderValue.Any) || t.Compare(ours, useStrongComparison: false));
    }

    /// <summary>
    /// Absent → valid, null. Present → valid only as invariant digits with no sign that fit an <see cref="int"/>.
    /// Repeated (<c>v=1&amp;v=2</c>) is invalid.
    /// </summary>
    public static bool TryParseV(StringValues raw, out int? v)
    {
        v = null;
        if (raw.Count == 0)
        {
            return true;
        }

        if (raw.Count > 1 || raw[0] is not { Length: > 0 and <= 10 } text || !text.All(char.IsAsciiDigit)
            || !int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
        {
            return false;
        }

        v = value;
        return true;
    }

    /// <summary><c>immutable</c> for a year when <c>v</c> equals the response's version; otherwise the default with <c>stale-while-revalidate</c>.</summary>
    public static string CacheControl(int? v, int version, int maxAgeSeconds)
        => v == version
            ? Immutable
            : $"public, max-age={maxAgeSeconds.ToString(CultureInfo.InvariantCulture)}, stale-while-revalidate=86400";
}

/// <summary>Where <see cref="ContentCacheAttribute"/> leaves the snapshot and version for the action.</summary>
public static class ContentHttpContextExtensions
{
    private static readonly object SnapshotKey = new();
    private static readonly object VersionKey = new();

    public static void SetContentSnapshot(this HttpContext context, ContentSnapshot snapshot, int contentVersion)
    {
        context.Items[SnapshotKey] = snapshot;
        context.Items[VersionKey] = contentVersion;
    }

    public static ContentSnapshot GetContentSnapshot(this HttpContext context)
        => context.Items[SnapshotKey] as ContentSnapshot
           ?? throw new InvalidOperationException("No content snapshot: put [ContentCache(...)] on the action.");

    public static int GetContentVersion(this HttpContext context)
        => context.Items[VersionKey] as int?
           ?? throw new InvalidOperationException("No content version: put [ContentCache(...)] on the action.");
}
