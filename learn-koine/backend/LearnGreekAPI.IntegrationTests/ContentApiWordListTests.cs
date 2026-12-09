using System.Net;
using System.Text.Json;
using LearnGreekAPI.Content.Api;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace LearnGreekAPI.IntegrationTests;

/// <summary>
/// Plan item C3, slice C3.3: <c>GET /api/v1/grammar/word-lists</c> and <c>…/word-lists/{id}</c> on the real seeded
/// database (content-api.md section 2 "C3.3 Word lists", 4.6, 4.7, section 8).
/// </summary>
[Collection(ContentApiCollection.Name)]
public class ContentApiWordListTests(ContentApiFixture fixture)
{
    /// <summary>
    /// Item counts of the seed after capitalised duplicates were merged by match key (the design first said 103
    /// prepositions and 929 items; the seed has 754). Also checked against the database below.
    /// </summary>
    private static readonly (string Id, int Items)[] ExpectedLists =
    [
        ("articles", 25),
        ("pronouns", 317),
        ("prepositions", 80),
        ("conjunctions", 74),
        ("adverbs", 251),
        ("interjections", 7),
    ];

    private static readonly string[] ParsingFields =
    [
        "code", "partOfSpeech", "subtype", "tense", "isSecondForm", "voice", "isDeponent", "mood", "person",
        "cases", "number", "genders", "description",
    ];

    private readonly ContentApiFactory _api = fixture.Factory;

    // ---- GET /api/v1/grammar/word-lists ------------------------------------------------------

    [Fact]
    public async Task ListsAreSixInFixedOrderWithItemCountsInOneQuery()
    {
        var grammar = await GrammarVersionAsync();
        var client = _api.CreateClient();
        await client.GetAsync("/api/v1/books"); // loads the snapshot

        _api.Commands.Reset();
        var response = await client.GetAsync("/api/v1/grammar/word-lists");
        var json = await HttpAssert.JsonAsync(response);
        Assert.Equal(1, _api.Commands.Count);

        Assert.Equal(["contentVersion", "wordLists"], json.EnumerateObject().Select(p => p.Name));
        Assert.Equal(grammar, json.GetProperty("contentVersion").GetInt32());

        var lists = json.GetProperty("wordLists").EnumerateArray().ToList();
        Assert.Equal(ExpectedLists.Select(l => l.Id), lists.Select(l => l.GetProperty("id").GetString()));
        Assert.Equal(ExpectedLists.Select(l => l.Items), lists.Select(l => l.GetProperty("itemCount").GetInt32()));
        Assert.Equal(754, lists.Sum(l => l.GetProperty("itemCount").GetInt32()));

        var counts = await ItemCountsFromDatabaseAsync();
        foreach (var list in lists)
        {
            Assert.Equal(["id", "name", "description", "purpose", "itemCount"], list.EnumerateObject().Select(p => p.Name));
            Assert.Equal(counts[list.GetProperty("id").GetString()!], list.GetProperty("itemCount").GetInt32());
            Assert.False(string.IsNullOrEmpty(list.GetProperty("name").GetString()));
        }

        Assert.Equal("Prepositions", lists[2].GetProperty("name").GetString());
        Assert.Equal("quiz-gloss", lists[2].GetProperty("purpose").GetString());
        Assert.Equal("reference", lists[0].GetProperty("purpose").GetString());

        Assert.Equal($"W/\"r{ContentApiShape.ShapeRevision}-grammar{grammar}\"", response.Headers.ETag?.ToString());
        Assert.Equal("public, max-age=300, stale-while-revalidate=86400", response.Headers.CacheControl?.ToString());
    }

    // ---- GET /api/v1/grammar/word-lists/{id} -------------------------------------------------

    [Fact]
    public async Task PrepositionsAreAllItemsInSortOrderWithGlossInTwoQueries()
    {
        var grammar = await GrammarVersionAsync();
        var client = _api.CreateClient();
        await client.GetAsync("/api/v1/books");

        _api.Commands.Reset();
        var response = await client.GetAsync("/api/v1/grammar/word-lists/prepositions");
        var json = await HttpAssert.JsonAsync(response);
        Assert.Equal(2, _api.Commands.Count);

        Assert.Equal(["contentVersion", "wordList", "items"], json.EnumerateObject().Select(p => p.Name));
        Assert.Equal(grammar, json.GetProperty("contentVersion").GetInt32());
        var list = json.GetProperty("wordList");
        Assert.Equal("prepositions", list.GetProperty("id").GetString());
        Assert.Equal(80, list.GetProperty("itemCount").GetInt32());

        var items = json.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(80, items.Count);
        Assert.Equal(await ItemIdsInSortOrderAsync("prepositions"), items.Select(i => i.GetProperty("id").GetInt32()));
        foreach (var item in items)
        {
            Assert.Equal(["id", "text", "matchKey", "gloss", "parsing", "data"], item.EnumerateObject().Select(p => p.Name));
            Assert.False(string.IsNullOrEmpty(item.GetProperty("gloss").GetString()));
            Assert.Equal(JsonValueKind.Null, item.GetProperty("parsing").ValueKind);
            Assert.Equal(JsonValueKind.Null, item.GetProperty("data").ValueKind);
        }

        // The frontend quiz compares glosses exactly, so the elided form keeps its full gloss.
        var di = Assert.Single(items, i => i.GetProperty("matchKey").GetString() == "διʼ");
        Assert.Equal("διʼ", di.GetProperty("text").GetString());
        Assert.Equal("through/because of", di.GetProperty("gloss").GetString());

        Assert.Equal($"W/\"r{ContentApiShape.ShapeRevision}-grammar{grammar}\"", response.Headers.ETag?.ToString());
        Assert.Equal(["Accept-Encoding"], response.Headers.Vary);
    }

    [Fact]
    public async Task PronounItemsCarryAParsingObject()
    {
        var json = await HttpAssert.JsonAsync(await _api.CreateClient().GetAsync("/api/v1/grammar/word-lists/pronouns"));
        var items = json.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(317, items.Count);

        foreach (var item in items)
        {
            var parsing = item.GetProperty("parsing");
            Assert.Equal(JsonValueKind.Object, parsing.ValueKind);
            Assert.Equal(ParsingFields, parsing.EnumerateObject().Select(p => p.Name));
            Assert.Equal("pronoun", parsing.GetProperty("partOfSpeech").GetString());
            Assert.Equal(JsonValueKind.Array, parsing.GetProperty("cases").ValueKind);
            Assert.False(string.IsNullOrEmpty(parsing.GetProperty("description").GetString()));
        }

        var allelois = Assert.Single(items, i => i.GetProperty("matchKey").GetString() == "ἀλλήλοις");
        Assert.Equal("one another", allelois.GetProperty("gloss").GetString());
        var p = allelois.GetProperty("parsing");
        Assert.Equal("C-DPN", p.GetProperty("code").GetString());
        Assert.Equal(["dative"], p.GetProperty("cases").EnumerateArray().Select(c => c.GetString()));
        Assert.Equal("plural", p.GetProperty("number").GetString());
        Assert.Equal(["neuter"], p.GetProperty("genders").EnumerateArray().Select(c => c.GetString()));
        Assert.Equal(JsonValueKind.Null, p.GetProperty("person").ValueKind);
        Assert.False(p.GetProperty("isDeponent").GetBoolean());
    }

    [Fact]
    public async Task ArticleItemsCarryDataAsAJsonObject()
    {
        var response = await _api.CreateClient().GetAsync("/api/v1/grammar/word-lists/articles");
        var raw = await response.Content.ReadAsStringAsync();
        var json = await HttpAssert.JsonAsync(response);
        var items = json.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(25, items.Count);

        foreach (var item in items)
        {
            Assert.Equal(JsonValueKind.Object, item.GetProperty("data").ValueKind);
            Assert.Equal("article", item.GetProperty("parsing").GetProperty("partOfSpeech").GetString());
        }

        var to = Assert.Single(items, i => i.GetProperty("matchKey").GetString() == "τό");
        var data = to.GetProperty("data");
        Assert.Equal(["nominative", "accusative"], data.GetProperty("case").EnumerateArray().Select(c => c.GetString()));
        Assert.Equal("singular", data.GetProperty("number").GetString());
        Assert.Equal(["neuter"], data.GetProperty("gender").EnumerateArray().Select(c => c.GetString()));
        Assert.Equal(JsonValueKind.Null, to.GetProperty("gloss").ValueKind);

        Assert.DoesNotContain("\"data\":\"", raw);
        Assert.DoesNotContain("\\u", raw);
    }

    [Fact]
    public async Task EveryListReturnsAllItsItemsInSortOrder()
    {
        var client = _api.CreateClient();
        foreach (var (id, count) in ExpectedLists)
        {
            var json = await HttpAssert.JsonAsync(await client.GetAsync($"/api/v1/grammar/word-lists/{id}"));
            var items = json.GetProperty("items").EnumerateArray().ToList();
            Assert.Equal(count, items.Count);
            Assert.Equal(count, json.GetProperty("wordList").GetProperty("itemCount").GetInt32());
            Assert.Equal(await ItemIdsInSortOrderAsync(id), items.Select(i => i.GetProperty("id").GetInt32()));

            var withParsing = id is "articles" or "pronouns" or "adverbs" or "interjections";
            Assert.All(items, i => Assert.Equal(
                withParsing ? JsonValueKind.Object : JsonValueKind.Null, i.GetProperty("parsing").ValueKind));
            Assert.All(items, i => Assert.NotEqual(JsonValueKind.String, i.GetProperty("data").ValueKind));
        }
    }

    [Fact]
    public async Task UnknownListIsProblemWordListNotFound()
    {
        var client = _api.CreateClient();
        await client.GetAsync("/api/v1/books");

        _api.Commands.Reset();
        var json = await HttpAssert.ProblemAsync(
            await client.GetAsync("/api/v1/grammar/word-lists/particles"), HttpStatusCode.NotFound, "word-list-not-found");
        Assert.Equal(1, _api.Commands.Count);
        Assert.Equal("particles", json.GetProperty("id").GetString());
        Assert.Equal("/api/v1/grammar/word-lists/particles", json.GetProperty("instance").GetString());
    }

    [Theory]
    [InlineData("Prepositions")]
    [InlineData("word_lists")]
    [InlineData("list1")]
    [InlineData("%CE%B1")] // α
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")] // 41 characters
    public async Task MalformedListIdIsProblemInvalidParameter(string id)
    {
        var json = await HttpAssert.ProblemAsync(
            await _api.CreateClient().GetAsync($"/api/v1/grammar/word-lists/{id}"), HttpStatusCode.BadRequest, "invalid-parameter");
        Assert.True(json.GetProperty("errors").TryGetProperty("id", out _), id);
    }

    [Theory]
    [InlineData("/api/v1/grammar/word-lists")]
    [InlineData("/api/v1/grammar/word-lists/pronouns")]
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
        Assert.Equal(0, _api.Commands.Count);
    }

    [Fact]
    public async Task ImmutableWithTheCurrentGrammarVersion()
    {
        var grammar = await GrammarVersionAsync();
        var response = await _api.CreateClient().GetAsync($"/api/v1/grammar/word-lists/articles?v={grammar}");
        await HttpAssert.JsonAsync(response);
        Assert.Equal("public, max-age=31536000, immutable", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public void TheEndpointPolicyTestSeesTheWordListEndpoints()
    {
        // ContentApiFoundationTests.EveryV1EndpointHasTheContentPolicies checks every api/v1 endpoint; this makes
        // sure the word-list actions are among them, with [ContentCache] on the grammar area.
        var endpoints = _api.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<ControllerActionDescriptor>()?.ControllerName == "Grammar")
            .ToDictionary(e => e.RoutePattern.RawText!.TrimStart('/'));

        Assert.Equal(
            ["api/v1/grammar/word-lists", "api/v1/grammar/word-lists/{id}"],
            endpoints.Keys.Order(StringComparer.Ordinal));
        foreach (var e in endpoints.Values)
        {
            Assert.Equal([ContentAreaIds.Grammar], e.Metadata.GetMetadata<ContentCacheAttribute>()!.Areas);
        }
    }

    // ---- helpers ---------------------------------------------------------------------------

    private async Task<int> GrammarVersionAsync()
    {
        await using var conn = await fixture.Database.OpenAsync();
        await using var cmd = new Npgsql.NpgsqlCommand("SELECT \"Version\" FROM \"ContentAreas\" WHERE \"Id\" = 'grammar'", conn);
        return (int)(await cmd.ExecuteScalarAsync())!;
    }

    private async Task<Dictionary<string, int>> ItemCountsFromDatabaseAsync()
    {
        await using var conn = await fixture.Database.OpenAsync();
        await using var cmd = new Npgsql.NpgsqlCommand(
            "SELECT l.\"Id\", count(i.\"Id\")::int FROM \"WordLists\" l LEFT JOIN \"WordListItems\" i ON i.\"WordListId\" = l.\"Id\" GROUP BY l.\"Id\"", conn);
        await using var reader = await cmd.ExecuteReaderAsync();
        var result = new Dictionary<string, int>();
        while (await reader.ReadAsync())
        {
            result[reader.GetString(0)] = reader.GetInt32(1);
        }

        return result;
    }

    private async Task<List<int>> ItemIdsInSortOrderAsync(string listId)
    {
        await using var conn = await fixture.Database.OpenAsync();
        await using var cmd = new Npgsql.NpgsqlCommand(
            "SELECT \"Id\" FROM \"WordListItems\" WHERE \"WordListId\" = @id ORDER BY \"SortOrder\", \"Id\"", conn);
        cmd.Parameters.AddWithValue("id", listId);
        await using var reader = await cmd.ExecuteReaderAsync();
        var result = new List<int>();
        while (await reader.ReadAsync())
        {
            result.Add(reader.GetInt32(0));
        }

        return result;
    }
}
