using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using LearnGreekAPI.Content.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;

namespace LearnGreekAPI.IntegrationTests;

/// <summary>
/// Plan item C3.1: the content API foundation on the real seeded database (content-api.md section 2,
/// "C3.1 Foundation", acceptance checklist). Copy this class's patterns for new content endpoints.
/// </summary>
[Collection(ContentApiCollection.Name)]
public class ContentApiFoundationTests(ContentApiFixture fixture)
{
    private readonly ContentApiFactory _api = fixture.Factory;

    // ---- GET /api/v1/content/version -------------------------------------------------------

    [Fact]
    public async Task VersionReturnsTheAreaVersionsAndAttribution()
    {
        var areas = await AreaVersionsAsync();
        var client = _api.CreateClient();
        await client.GetAsync("/api/v1/content/version"); // loads the snapshot

        _api.Commands.Reset();
        var response = await client.GetAsync("/api/v1/content/version");
        var json = await HttpAssert.JsonAsync(response);
        Assert.Equal(0, _api.Commands.Count);

        Assert.Equal("contentVersion", json.EnumerateObject().First().Name);
        Assert.Equal(areas["all"], json.GetProperty("contentVersion").GetInt32());
        var jsonAreas = json.GetProperty("areas");
        Assert.Equal(["text", "vocabulary", "grammar"], jsonAreas.EnumerateObject().Select(p => p.Name));
        foreach (var area in new[] { "text", "vocabulary", "grammar" })
        {
            Assert.Equal(areas[area], jsonAreas.GetProperty(area).GetInt32());
        }

        var attribution = Assert.Single(json.GetProperty("attribution").EnumerateArray());
        Assert.Equal("text", attribution.GetProperty("area").GetString());
        Assert.Equal("CC BY 4.0", attribution.GetProperty("license").GetString());
        Assert.Equal("https://greekcntr.org", attribution.GetProperty("url").GetString());

        Assert.Equal($"W/\"r{ContentApiShape.ShapeRevision}-all{areas["all"]}\"", response.Headers.ETag?.ToString());
        Assert.Equal("public, max-age=60, stale-while-revalidate=86400", response.Headers.CacheControl?.ToString());
    }

    // ---- GET /api/v1/books -----------------------------------------------------------------

    [Fact]
    public async Task BooksAre27InCanonicalOrderFromTheSnapshotWithNoQuery()
    {
        var areas = await AreaVersionsAsync();
        var client = _api.CreateClient();
        await client.GetAsync("/api/v1/books");

        _api.Commands.Reset();
        var response = await client.GetAsync("/api/v1/books");
        var json = await HttpAssert.JsonAsync(response);
        Assert.Equal(0, _api.Commands.Count);

        Assert.Equal(areas["text"], json.GetProperty("contentVersion").GetInt32());
        var books = json.GetProperty("books").EnumerateArray().ToList();
        Assert.Equal(Enumerable.Range(40, 27), books.Select(b => b.GetProperty("id").GetInt32()));

        var matthew = books[0];
        Assert.Equal(
            ["id", "usfm", "osis", "name", "greekTitle", "greekShortTitle", "chapterLastVerses", "missingVerses"],
            matthew.EnumerateObject().Select(p => p.Name));
        Assert.Equal("MAT", matthew.GetProperty("usfm").GetString());
        Assert.Equal("Matt", matthew.GetProperty("osis").GetString());
        Assert.Equal("Matthew", matthew.GetProperty("name").GetString());
        Assert.Equal("Μαθθαῖον", matthew.GetProperty("greekShortTitle").GetString());
        Assert.Equal(
            [25, 23, 17, 25, 48, 34, 29, 34, 38, 42, 30, 50, 58, 36, 39, 28, 27, 35, 30, 34, 46, 46, 39, 51, 46, 75, 66, 20],
            matthew.GetProperty("chapterLastVerses").EnumerateArray().Select(e => e.GetInt32()));
        Assert.Equal("""{"16":[3],"17":[21],"18":[11],"23":[14]}""", matthew.GetProperty("missingVerses").GetRawText());

        Assert.Equal(18, books.Sum(b => b.GetProperty("missingVerses").EnumerateObject().Count()));

        // Every book against the database: highest verse per chapter and the gaps below it.
        var expected = await ChapterStructureFromDatabaseAsync();
        foreach (var book in books)
        {
            var id = book.GetProperty("id").GetInt32();
            Assert.Equal(expected[id].LastVerses, book.GetProperty("chapterLastVerses").EnumerateArray().Select(e => e.GetInt32()));
            Assert.Equal(expected[id].Missing, book.GetProperty("missingVerses").GetRawText());
        }

        Assert.Equal($"W/\"r{ContentApiShape.ShapeRevision}-text{areas["text"]}\"", response.Headers.ETag?.ToString());
        Assert.Equal("public, max-age=300, stale-while-revalidate=86400", response.Headers.CacheControl?.ToString());
        Assert.Equal(["Accept-Encoding"], response.Headers.Vary);
    }

    [Fact]
    public async Task GreekTextIsUnescaped()
    {
        var response = await _api.CreateClient().GetAsync("/api/v1/books");
        var raw = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"greekShortTitle\":\"Μαθθαῖον\"", raw);
        Assert.DoesNotContain("\\u", raw);
    }

    // ---- [ContentCache]: ETag, If-None-Match, ?v= --------------------------------------------

    [Theory]
    [InlineData("/api/v1/books")]
    [InlineData("/api/v1/content/version")]
    public async Task IfNoneMatchGives304WithNoBodyAndNoQuery(string path)
    {
        var client = _api.CreateClient();
        var first = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var etag = first.Headers.ETag!;

        _api.Commands.Reset();
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.IfNoneMatch.Add(etag);
        var second = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
        Assert.Empty(await second.Content.ReadAsByteArrayAsync());
        Assert.Equal(etag, second.Headers.ETag);
        Assert.Equal(first.Headers.CacheControl, second.Headers.CacheControl);
        Assert.Contains("Accept-Encoding", second.Headers.Vary);
        Assert.Equal(0, _api.Commands.Count);
    }

    [Theory]
    [InlineData("*")]
    [InlineData("\"other\", {etag}")]
    [InlineData("{strong}")]
    public async Task IfNoneMatchUsesWeakComparisonListsAndStar(string header)
    {
        var client = _api.CreateClient();
        var etag = (await client.GetAsync("/api/v1/books")).Headers.ETag!.ToString();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/books");
        request.Headers.TryAddWithoutValidation("If-None-Match", header.Replace("{etag}", etag).Replace("{strong}", etag[2..]));
        Assert.Equal(HttpStatusCode.NotModified, (await client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task AStaleETagGetsTheFullResponse()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/books");
        request.Headers.IfNoneMatch.Add(new EntityTagHeaderValue("\"r0-text0\"", isWeak: true));
        var response = await _api.CreateClient().SendAsync(request);
        await HttpAssert.JsonAsync(response);
    }

    [Fact]
    public async Task VersionParameterRules()
    {
        var text = (await AreaVersionsAsync())["text"];
        var client = _api.CreateClient();

        var current = await client.GetAsync($"/api/v1/books?v={text}");
        await HttpAssert.JsonAsync(current);
        Assert.Equal("public, max-age=31536000, immutable", current.Headers.CacheControl?.ToString());

        foreach (var other in new[] { text + 1, text - 1 })
        {
            var response = await client.GetAsync($"/api/v1/books?v={other}");
            await HttpAssert.JsonAsync(response);
            Assert.Equal("public, max-age=300, stale-while-revalidate=86400", response.Headers.CacheControl?.ToString());
        }

        // 304 for ?v=current keeps the immutable Cache-Control.
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/books?v={text}");
        request.Headers.IfNoneMatch.Add(current.Headers.ETag!);
        var notModified = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NotModified, notModified.StatusCode);
        Assert.Equal("public, max-age=31536000, immutable", notModified.Headers.CacheControl?.ToString());

        foreach (var bad in new[] { "abc", "-1", "%2B1", "1.5", "", "99999999999" })
        {
            var response = await client.GetAsync($"/api/v1/books?v={bad}");
            var problem = await HttpAssert.ProblemAsync(response, HttpStatusCode.BadRequest, "invalid-parameter");
            Assert.True(problem.GetProperty("errors").TryGetProperty("v", out _), bad);
        }
    }

    [Fact]
    public async Task UnknownQueryParametersAreIgnored()
        => await HttpAssert.JsonAsync(await _api.CreateClient().GetAsync("/api/v1/books?foo=bar"));

    // ---- Errors and the /api/v1 fallback ----------------------------------------------------

    [Theory]
    [InlineData("/api/v1/nope")]
    [InlineData("/api/v1")]
    [InlineData("/api/v1/books/extra/segments")]
    [InlineData("/api/v1/verses")] // only verses/{ref} and verses/random exist (C3.2)
    public async Task UnknownPathsUnderV1AreProblemNotFound(string path)
    {
        var json = await HttpAssert.ProblemAsync(await _api.CreateClient().GetAsync(path), HttpStatusCode.NotFound, "not-found");
        Assert.Equal(path, json.GetProperty("instance").GetString());
    }

    [Theory]
    [InlineData("POST", "/api/v1/books")]
    [InlineData("HEAD", "/api/v1/books")]
    [InlineData("DELETE", "/api/v1/content/version")]
    [InlineData("POST", "/api/v1/nope")]
    public async Task OtherMethodsUnderV1AreProblemMethodNotAllowed(string method, string path)
    {
        var response = await _api.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), path));
        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Equal(["GET"], response.Content.Headers.Allow);
        if (method != "HEAD")
        {
            await HttpAssert.ProblemAsync(response, HttpStatusCode.MethodNotAllowed, "method-not-allowed");
        }
    }

    [Fact]
    public async Task ExistingEndpointsBehaveAsBefore()
    {
        var client = _api.CreateClient();

        var unknown = await client.GetAsync("/api/nope");
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Empty(await unknown.Content.ReadAsByteArrayAsync());

        var health = await client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal("""{"status":"ok"}""", await health.Content.ReadAsStringAsync());

        // [ApiController]'s standard validation problem, not the content API's invalid-parameter.
        var login = await client.PostAsync("/api/Auth/login", new StringContent("", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, login.StatusCode);
        var problem = JsonDocument.Parse(await login.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("https://tools.ietf.org/html/rfc9110#section-15.5.1", problem.GetProperty("type").GetString());

        var wrongPassword = await client.PostAsync("/api/Auth/login",
            new StringContent("""{"username":"nobody-c31","password":"x"}""", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/VerseScores")).StatusCode);
    }

    // ---- CORS ------------------------------------------------------------------------------

    [Fact]
    public async Task ContentIsOpenToAnyOriginForGet()
    {
        var client = _api.CreateClient();
        using var get = new HttpRequestMessage(HttpMethod.Get, "/api/v1/books");
        get.Headers.Add("Origin", "https://example.org");
        var response = await client.SendAsync(get);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("*", HttpAssert.Header(response, "Access-Control-Allow-Origin"));
        Assert.Equal(["ETag", "Retry-After"], HttpAssert.Header(response, "Access-Control-Expose-Headers")!.Split(',', StringSplitOptions.TrimEntries));
        Assert.Null(HttpAssert.Header(response, "Access-Control-Allow-Credentials"));

        using var preflight = new HttpRequestMessage(HttpMethod.Options, "/api/v1/books");
        preflight.Headers.Add("Origin", "https://example.org");
        preflight.Headers.Add("Access-Control-Request-Method", "GET");
        preflight.Headers.Add("Access-Control-Request-Headers", "if-none-match");
        var pre = await client.SendAsync(preflight);
        Assert.Equal(HttpStatusCode.NoContent, pre.StatusCode);
        Assert.Equal("*", HttpAssert.Header(pre, "Access-Control-Allow-Origin"));
        Assert.Equal("GET", HttpAssert.Header(pre, "Access-Control-Allow-Methods"));
        Assert.Equal("86400", HttpAssert.Header(pre, "Access-Control-Max-Age"));

        using var notFound = new HttpRequestMessage(HttpMethod.Get, "/api/v1/nope");
        notFound.Headers.Add("Origin", "https://example.org");
        Assert.Equal("*", HttpAssert.Header(await client.SendAsync(notFound), "Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task AuthKeepsTheAllowFrontendPolicy()
    {
        var client = _api.CreateClient();

        var allowed = await client.SendAsync(Preflight("/api/Auth/login", ContentApiFactory.FrontendOrigin, "POST"));
        Assert.Equal(ContentApiFactory.FrontendOrigin, HttpAssert.Header(allowed, "Access-Control-Allow-Origin"));
        Assert.Equal("true", HttpAssert.Header(allowed, "Access-Control-Allow-Credentials"));

        var other = await client.SendAsync(Preflight("/api/Auth/login", "https://example.org", "POST"));
        Assert.Null(HttpAssert.Header(other, "Access-Control-Allow-Origin"));

        static HttpRequestMessage Preflight(string path, string origin, string method)
        {
            var m = new HttpRequestMessage(HttpMethod.Options, path);
            m.Headers.Add("Origin", origin);
            m.Headers.Add("Access-Control-Request-Method", method);
            return m;
        }
    }

    // ---- Compression -----------------------------------------------------------------------

    [Theory]
    [InlineData("br")]
    [InlineData("gzip")]
    public async Task ContentResponsesAreCompressedWhenAsked(string encoding)
    {
        var client = _api.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/books");
        request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue(encoding));
        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([encoding], response.Content.Headers.ContentEncoding);
        Assert.Contains("Accept-Encoding", response.Headers.Vary);

        var compressed = await response.Content.ReadAsByteArrayAsync();
        await using Stream decoder = encoding == "br"
            ? new BrotliStream(new MemoryStream(compressed), CompressionMode.Decompress)
            : new GZipStream(new MemoryStream(compressed), CompressionMode.Decompress);
        using var reader = new StreamReader(decoder, Encoding.UTF8);
        var text = await reader.ReadToEndAsync();

        Assert.True(compressed.Length * 2 < Encoding.UTF8.GetByteCount(text), $"{compressed.Length} vs {text.Length}");
        Assert.Contains("Μαθθαῖον", text);
        Assert.Equal(27, JsonDocument.Parse(text).RootElement.GetProperty("books").GetArrayLength());
    }

    [Fact]
    public async Task ProblemsAreCompressedAndOtherPathsAreNot()
    {
        var client = _api.CreateClient();

        using var problem = new HttpRequestMessage(HttpMethod.Get, "/api/v1/nope");
        problem.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("br"));
        Assert.Equal(["br"], (await client.SendAsync(problem)).Content.Headers.ContentEncoding);

        using var health = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        health.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("br"));
        Assert.Empty((await client.SendAsync(health)).Content.Headers.ContentEncoding);
    }

    // ---- Every /api/v1 endpoint carries the content policies --------------------------------

    [Fact]
    public void EveryV1EndpointHasTheContentPolicies()
    {
        var endpoints = _api.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => (e.RoutePattern.RawText ?? "").TrimStart('/').StartsWith("api/v1", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var names = endpoints.Select(e => e.RoutePattern.RawText!.TrimStart('/')).ToList();
        Assert.Contains("api/v1/content/version", names);
        Assert.Contains("api/v1/books", names);
        Assert.Contains("api/v1/{**path}", names);

        foreach (var e in endpoints)
        {
            var name = e.RoutePattern.RawText;
            Assert.True(e.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName == RateLimitPolicies.Content, $"{name}: rate limit");
            Assert.True(e.Metadata.GetMetadata<ICorsMetadata>() is IEnableCorsAttribute { PolicyName: CorsPolicies.PublicContent }, $"{name}: CORS");
            Assert.True(e.Metadata.GetMetadata<IAllowAnonymous>() is not null, $"{name}: AllowAnonymous");
            Assert.True(e.Metadata.GetMetadata<IAuthorizeData>() is null, $"{name}: no Authorize");

            if (e.Metadata.GetMetadata<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>() is not null)
            {
                Assert.True(e.Metadata.GetMetadata<ContentCacheAttribute>() is not null, $"{name}: [ContentCache]");
                Assert.Equal(["GET"], e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods);
            }
        }

        // And nothing outside /api/v1 uses them.
        var others = _api.Services.GetRequiredService<EndpointDataSource>().Endpoints.Except(endpoints);
        Assert.All(others, e => Assert.False(e.Metadata.GetMetadata<ICorsMetadata>() is IEnableCorsAttribute { PolicyName: CorsPolicies.PublicContent }));
    }

    // ---- The snapshot on the real books ------------------------------------------------------

    [Theory]
    [InlineData("Matt.1.1", null)]
    [InlineData("40017020", null)]
    [InlineData("Matt.17.21", "verse-omitted")]
    [InlineData("John.8.1", "verse-omitted")]
    [InlineData("John.7.53", "verse-not-found")]
    [InlineData("3JN.1.15", null)]
    [InlineData("Rev.22.21", null)]
    [InlineData("Rev.23.1", "chapter-not-found")]
    [InlineData("1-Corinthians.16.24", null)]
    public async Task ReferencesResolveAgainstTheRealEdition(string input, string? problemType)
    {
        await _api.CreateClient().GetAsync("/api/v1/books");
        var snapshot = _api.Services.GetRequiredService<ContentSnapshotStore>().Current!;
        Assert.Equal(7914, snapshot.Verses.Count);
        Assert.Equal(27, snapshot.Books.Aliases.Keys.Values.Distinct().Count());

        var ok = VerseReference.TryResolve(input, snapshot, out _, out var problem);
        Assert.Equal(problemType is null, ok);
        Assert.Equal(problemType, problem?.Type);
    }

    // ---- helpers ---------------------------------------------------------------------------

    private async Task<Dictionary<string, int>> AreaVersionsAsync()
    {
        await using var conn = await fixture.Database.OpenAsync();
        await using var cmd = new Npgsql.NpgsqlCommand("SELECT \"Id\", \"Version\" FROM \"ContentAreas\"", conn);
        await using var reader = await cmd.ExecuteReaderAsync();
        var result = new Dictionary<string, int>();
        while (await reader.ReadAsync())
        {
            result[reader.GetString(0)] = reader.GetInt32(1);
        }

        return result;
    }

    private async Task<Dictionary<int, (List<int> LastVerses, string Missing)>> ChapterStructureFromDatabaseAsync()
    {
        await using var conn = await fixture.Database.OpenAsync();
        await using var cmd = new Npgsql.NpgsqlCommand(
            "SELECT \"BookId\", \"Chapter\", array_agg(\"VerseNumber\" ORDER BY \"VerseNumber\") FROM \"Verses\" GROUP BY 1, 2 ORDER BY 1, 2", conn);
        await using var reader = await cmd.ExecuteReaderAsync();
        var chapters = new List<(int Book, int Chapter, short[] Verses)>();
        while (await reader.ReadAsync())
        {
            chapters.Add((reader.GetInt16(0), reader.GetInt16(1), reader.GetFieldValue<short[]>(2)));
        }

        return chapters.GroupBy(c => c.Book).ToDictionary(g => g.Key, g =>
        {
            var last = g.Select(c => (int)c.Verses.Max()).ToList();
            var missing = g
                .Select(c => (c.Chapter, Gaps: Enumerable.Range(1, c.Verses.Max()).Except(c.Verses.Select(v => (int)v)).ToList()))
                .Where(c => c.Gaps.Count > 0)
                .Select(c => $"\"{c.Chapter}\":[{string.Join(",", c.Gaps)}]");
            return (last, "{" + string.Join(",", missing) + "}");
        });
    }
}
