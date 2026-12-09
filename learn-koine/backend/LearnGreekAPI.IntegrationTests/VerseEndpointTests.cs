using System.Net;
using System.Text.Json;
using LearnGreekAPI.Content.Api;
using Npgsql;

namespace LearnGreekAPI.IntegrationTests;

/// <summary>
/// Plan item C3.2: <c>GET /api/v1/verses/{ref}</c> and <c>GET /api/v1/verses/random</c> on the real seeded
/// database (content-api.md section 2, "C3.2 Verses", acceptance checklist).
/// </summary>
[Collection(ContentApiCollection.Name)]
public class VerseEndpointTests(ContentApiFixture fixture)
{
    private readonly ContentApiFactory _api = fixture.Factory;

    private static readonly string[] VerseFields = ["ref", "osisRef", "book", "chapter", "verseNumber", "text", "previousRef", "nextRef", "words"];

    private static readonly string[] WordFields =
        ["position", "text", "prefix", "suffix", "formId", "lemma", "gloss", "parsing", "legacyParse", "acceptedParsing", "quizGloss"];

    private static readonly string[] ParsingFields =
        ["code", "partOfSpeech", "subtype", "tense", "isSecondForm", "voice", "isDeponent", "mood", "person", "cases", "number", "genders", "description"];

    // ---- GET /api/v1/verses/{ref} ----------------------------------------------------------

    [Fact]
    public async Task BothReferenceFormsGiveTheSameBody()
    {
        var client = _api.CreateClient();
        var legacy = await client.GetAsync("/api/v1/verses/40001001");
        var dotted = await client.GetAsync("/api/v1/verses/Matt.1.1");
        var legacyBody = await legacy.Content.ReadAsStringAsync();
        Assert.Equal(legacyBody, await dotted.Content.ReadAsStringAsync());
        Assert.Equal(legacyBody, await (await client.GetAsync("/api/v1/verses/mat.1.1")).Content.ReadAsStringAsync());

        var json = await HttpAssert.JsonAsync(legacy);
        Assert.Equal(["contentVersion", "verse"], json.EnumerateObject().Select(p => p.Name));
        var verse = json.GetProperty("verse");
        Assert.Equal(VerseFields, verse.EnumerateObject().Select(p => p.Name));
        Assert.Equal("40001001", verse.GetProperty("ref").GetString());
        Assert.Equal("Matt.1.1", verse.GetProperty("osisRef").GetString());
        Assert.Equal("""{"id":40,"osis":"Matt","name":"Matthew","greekShortTitle":"Μαθθαῖον"}""", verse.GetProperty("book").GetRawText());
        Assert.Equal(1, verse.GetProperty("chapter").GetInt32());
        Assert.Equal(1, verse.GetProperty("verseNumber").GetInt32());
        Assert.StartsWith("Βίβλος γενέσεως", verse.GetProperty("text").GetString());

        var areas = await AreaVersionsAsync();
        Assert.Equal(Math.Max(areas["text"], areas["grammar"]), json.GetProperty("contentVersion").GetInt32());
        Assert.Equal($"W/\"r{ContentApiShape.ShapeRevision}-text{areas["text"]}-grammar{areas["grammar"]}\"", legacy.Headers.ETag?.ToString());
        Assert.Equal("public, max-age=300, stale-while-revalidate=86400", legacy.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task JesusInMatthew1_1IsGenitiveInContext()
    {
        var words = await WordsAsync("40001001");
        var jesus = words.Single(w => w.GetProperty("text").GetString() == "Ἰησοῦ");
        Assert.Equal(WordFields, jesus.EnumerateObject().Select(p => p.Name));
        Assert.Equal("˚", jesus.GetProperty("prefix").GetString());
        Assert.Equal("", jesus.GetProperty("suffix").GetString());

        var parsing = jesus.GetProperty("parsing");
        Assert.Equal(ParsingFields, parsing.EnumerateObject().Select(p => p.Name));
        Assert.Equal("""["genitive"]""", parsing.GetProperty("cases").GetRawText());
        Assert.Equal("noun", parsing.GetProperty("partOfSpeech").GetString());
        Assert.StartsWith("N-GSM-P｜Noun, genitive, singular, masculine", jesus.GetProperty("legacyParse").GetString());
        Assert.Equal(JsonValueKind.Null, jesus.GetProperty("acceptedParsing").ValueKind);
        Assert.Equal(JsonValueKind.Null, jesus.GetProperty("quizGloss").ValueKind);

        var lemma = jesus.GetProperty("lemma");
        Assert.Equal(["id", "text", "strong", "gloss"], lemma.EnumerateObject().Select(p => p.Name));
        Assert.Equal("Ἰησοῦς", lemma.GetProperty("text").GetString());
        Assert.Equal("G2424", lemma.GetProperty("strong").GetString());
        Assert.False(string.IsNullOrEmpty(jesus.GetProperty("gloss").GetString()));

        Assert.Equal(Enumerable.Range(1, words.Count), words.Select(w => w.GetProperty("position").GetInt32()));
    }

    [Fact]
    public async Task AmbiguousArticleIsLenientAndKeepsItsInContextParsing()
    {
        var words = await WordsAsync("John.1.5");
        var to = words.Single(w => w.GetProperty("position").GetInt32() == 2);
        Assert.Equal("τὸ", to.GetProperty("text").GetString());
        Assert.Equal("""{"cases":["nominative","accusative"],"numbers":["singular"],"genders":["neuter"]}""",
            to.GetProperty("acceptedParsing").GetRawText());
        Assert.Equal("""["nominative"]""", to.GetProperty("parsing").GetProperty("cases").GetRawText());
        Assert.Equal("""{"case":["nominative","accusative"],"number":"singular","gender":["neuter"]} definite article""",
            to.GetProperty("legacyParse").GetString());
        Assert.Equal("definite article, nominative, singular, neuter", to.GetProperty("parsing").GetProperty("description").GetString());
        Assert.Equal(JsonValueKind.Null, to.GetProperty("quizGloss").ValueKind);
    }

    [Fact]
    public async Task OnlyPrepositionsAndConjunctionsHaveAQuizGloss()
    {
        // John 1:5 has two conjunctions and a preposition; Acts 21:36 and Romans 1:1 add more variety.
        foreach (var reference in new[] { "John.1.5", "44021036", "Rom.1.1", "Matt.5.3" })
        {
            foreach (var w in await WordsAsync(reference))
            {
                var pos = w.GetProperty("parsing").GetProperty("partOfSpeech").GetString();
                var quiz = w.GetProperty("quizGloss");
                if (pos is "preposition" or "conjunction")
                {
                    Assert.False(string.IsNullOrEmpty(quiz.GetString()), $"{reference} {w.GetProperty("text")}");
                }
                else
                {
                    Assert.Equal(JsonValueKind.Null, quiz.ValueKind);
                }

                Assert.Equal(pos == "article", w.GetProperty("acceptedParsing").ValueKind == JsonValueKind.Object);
            }
        }

        var en = (await WordsAsync("John.1.5")).Single(w => w.GetProperty("text").GetString() == "ἐν");
        Assert.Equal("in/on/among", en.GetProperty("quizGloss").GetString()); // greekPrepositions.js
    }

    [Theory]
    [InlineData("40001001", null, "40001002")]
    [InlineData("40001025", "40001024", "40002001")]
    [InlineData("40017020", "40017019", "40017022")]
    [InlineData("40017022", "40017020", "40017023")]
    [InlineData("40028020", "40028019", "41001001")]
    [InlineData("43007052", "43007051", "43008012")]
    [InlineData("66022021", "66022020", null)]
    public async Task PreviousAndNextRollOverAndSkipOmittedVerses(string reference, string? previous, string? next)
    {
        var verse = (await HttpAssert.JsonAsync(await _api.CreateClient().GetAsync($"/api/v1/verses/{reference}?include=text"))).GetProperty("verse");
        Assert.Equal(previous, verse.GetProperty("previousRef").GetString());
        Assert.Equal(next, verse.GetProperty("nextRef").GetString());
    }

    [Fact]
    public async Task IncludeTextReturnsNoWordsInOneQuery()
    {
        var client = _api.CreateClient();
        await client.GetAsync("/api/v1/books"); // loads the snapshot

        _api.Commands.Reset();
        var json = await HttpAssert.JsonAsync(await client.GetAsync("/api/v1/verses/John.1.5?include=text"));
        Assert.Equal(1, _api.Commands.Count);
        Assert.Equal(JsonValueKind.Null, json.GetProperty("verse").GetProperty("words").ValueKind);
        Assert.StartsWith("Καὶ τὸ φῶς", json.GetProperty("verse").GetProperty("text").GetString());
    }

    [Fact]
    public async Task VerseByReferenceRunsThreeQueries()
    {
        var client = _api.CreateClient();
        await client.GetAsync("/api/v1/books");

        _api.Commands.Reset();
        await HttpAssert.JsonAsync(await client.GetAsync("/api/v1/verses/John.1.5"));
        Assert.Equal(3, _api.Commands.Count); // verse row, tokens, word-list items

        // A verse with no article, preposition or conjunction skips the word-list query.
        _api.Commands.Reset();
        await HttpAssert.JsonAsync(await client.GetAsync("/api/v1/verses/Matt.1.1"));
        Assert.Equal(2, _api.Commands.Count);

        // The largest verse is still three.
        _api.Commands.Reset();
        await HttpAssert.JsonAsync(await client.GetAsync($"/api/v1/verses/{await LargestVerseAsync()}"));
        Assert.Equal(3, _api.Commands.Count);
    }

    [Fact]
    public async Task IfNoneMatchGives304WithNoQuery()
    {
        var client = _api.CreateClient();
        var first = await client.GetAsync("/api/v1/verses/John.1.5");
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/verses/John.1.5");
        request.Headers.TryAddWithoutValidation("If-None-Match", first.Headers.ETag!.ToString());

        _api.Commands.Reset();
        var second = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
        Assert.Equal(0, _api.Commands.Count);
    }

    [Theory]
    [InlineData("4000100", HttpStatusCode.BadRequest, "invalid-reference")]
    [InlineData("Matt.1", HttpStatusCode.BadRequest, "invalid-reference")]
    [InlineData("Matt.0.1", HttpStatusCode.BadRequest, "invalid-reference")]
    [InlineData("40001000", HttpStatusCode.BadRequest, "invalid-reference")]
    [InlineData("Matthew.1.1.1", HttpStatusCode.BadRequest, "invalid-reference")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.1.1", HttpStatusCode.BadRequest, "invalid-reference")]
    [InlineData("39001001", HttpStatusCode.NotFound, "book-not-found")]
    [InlineData("Jub.1.1", HttpStatusCode.NotFound, "book-not-found")]
    [InlineData("Matt.29.1", HttpStatusCode.NotFound, "chapter-not-found")]
    [InlineData("Matt.1.26", HttpStatusCode.NotFound, "verse-not-found")]
    [InlineData("Matt.17.21", HttpStatusCode.NotFound, "verse-omitted")]
    [InlineData("43008001", HttpStatusCode.NotFound, "verse-omitted")]
    public async Task ReferenceErrors(string reference, HttpStatusCode status, string type)
    {
        var json = await HttpAssert.ProblemAsync(await _api.CreateClient().GetAsync($"/api/v1/verses/{reference}"), status, type);
        Assert.Equal(reference, json.GetProperty("reference").GetString());
    }

    [Theory]
    [InlineData("include=chapter")]
    [InlineData("include=words&include=text")]
    [InlineData("v=abc")]
    public async Task ParameterErrors(string query)
    {
        var json = await HttpAssert.ProblemAsync(await _api.CreateClient().GetAsync($"/api/v1/verses/Matt.1.1?{query}"),
            HttpStatusCode.BadRequest, "invalid-parameter");
        Assert.Equal(JsonValueKind.Object, json.GetProperty("errors").ValueKind);
    }

    [Fact]
    public async Task VerseOmittedNamesTheEdition()
    {
        var json = await HttpAssert.ProblemAsync(await _api.CreateClient().GetAsync("/api/v1/verses/Matt.17.21"), HttpStatusCode.NotFound, "verse-omitted");
        Assert.Contains("Statistical Restoration", json.GetProperty("detail").GetString());
    }

    // ---- GET /api/v1/verses/random ---------------------------------------------------------

    [Fact]
    public async Task RandomFromOneBookIsNeverCached()
    {
        var client = _api.CreateClient();
        for (var i = 0; i < 20; i++)
        {
            var response = await client.GetAsync("/api/v1/verses/random?book=3JN");
            var json = await HttpAssert.JsonAsync(response);
            Assert.Equal(["contentVersion", "excludeIgnored", "verse"], json.EnumerateObject().Select(p => p.Name));
            Assert.False(json.GetProperty("excludeIgnored").GetBoolean());
            Assert.StartsWith("64001", json.GetProperty("verse").GetProperty("ref").GetString());
            Assert.Equal(JsonValueKind.Array, json.GetProperty("verse").GetProperty("words").ValueKind);
            Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
            Assert.Null(response.Headers.ETag);
        }

        // If-None-Match is ignored.
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/verses/random?book=3JN");
        request.Headers.TryAddWithoutValidation("If-None-Match", "*");
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task RandomHonoursExcludeAndIgnoresItWhenItLeavesNothing()
    {
        var all = await RefsAsync(64);
        var client = _api.CreateClient();

        // Every verse but one excluded, in both reference forms and both repetition styles.
        var keep = all[^1];
        var others = all.Take(all.Count - 1).ToList();
        var query = string.Join("&", others.Select((r, i) => i % 2 == 0 ? $"exclude={r}" : $"exclude=3JN.1.{int.Parse(r[^3..])}"));
        for (var i = 0; i < 5; i++)
        {
            var json = await HttpAssert.JsonAsync(await client.GetAsync($"/api/v1/verses/random?book=64&{query}"));
            Assert.Equal(keep, json.GetProperty("verse").GetProperty("ref").GetString());
            Assert.False(json.GetProperty("excludeIgnored").GetBoolean());
        }

        var allExcluded = await HttpAssert.JsonAsync(await client.GetAsync($"/api/v1/verses/random?book=3JN&exclude={string.Join(",", all)}"));
        Assert.True(allExcluded.GetProperty("excludeIgnored").GetBoolean());
        Assert.StartsWith("64001", allExcluded.GetProperty("verse").GetProperty("ref").GetString());
    }

    [Fact]
    public async Task RandomFilters()
    {
        var client = _api.CreateClient();
        for (var i = 0; i < 10; i++)
        {
            var json = await HttpAssert.JsonAsync(await client.GetAsync("/api/v1/verses/random?book=MAT,MRK&book=Luke&minWords=5&maxWords=8&include=text"));
            var verse = json.GetProperty("verse");
            Assert.Contains(verse.GetProperty("book").GetProperty("id").GetInt32(), new[] { 40, 41, 42 });
            Assert.Equal(JsonValueKind.Null, verse.GetProperty("words").ValueKind);
            var words = verse.GetProperty("text").GetString()!.Split(' ').Length;
            Assert.InRange(words, 5, 8);
        }

        var chapter = await HttpAssert.JsonAsync(await client.GetAsync("/api/v1/verses/random?book=John&chapter=8"));
        Assert.StartsWith("43008", chapter.GetProperty("verse").GetProperty("ref").GetString());
    }

    [Fact]
    public async Task RandomIncludeTextRunsOneQuery()
    {
        var client = _api.CreateClient();
        await client.GetAsync("/api/v1/books");
        _api.Commands.Reset();
        await HttpAssert.JsonAsync(await client.GetAsync("/api/v1/verses/random?include=text"));
        Assert.Equal(1, _api.Commands.Count);
    }

    [Theory]
    [InlineData("book=Jub", "book")]
    [InlineData("chapter=1", "chapter")]
    [InlineData("book=MAT&book=MRK&chapter=1", "chapter")]
    [InlineData("book=MAT&chapter=0", "chapter")]
    [InlineData("minWords=0", "minWords")]
    [InlineData("maxWords=201", "maxWords")]
    [InlineData("minWords=9&maxWords=3", "maxWords")]
    [InlineData("exclude=Matt.1", "exclude")]
    [InlineData("include=all", "include")]
    public async Task RandomParameterErrors(string query, string parameter)
    {
        var json = await HttpAssert.ProblemAsync(await _api.CreateClient().GetAsync($"/api/v1/verses/random?{query}"),
            HttpStatusCode.BadRequest, "invalid-parameter");
        Assert.True(json.GetProperty("errors").TryGetProperty(parameter, out _), json.GetRawText());
    }

    [Fact]
    public async Task RandomExcludeIsLimitedTo100()
    {
        var query = string.Join("&", Enumerable.Range(1, 101).Select(i => $"exclude=Rev.1.{i % 20 + 1}"));
        await HttpAssert.ProblemAsync(await _api.CreateClient().GetAsync($"/api/v1/verses/random?{query}"), HttpStatusCode.BadRequest, "invalid-parameter");
    }

    [Fact]
    public async Task RandomExcludeOfAVerseNotInTheEditionIsIgnored()
    {
        var json = await HttpAssert.JsonAsync(await _api.CreateClient().GetAsync("/api/v1/verses/random?book=3JN&exclude=Matt.17.21&exclude=40099001"));
        Assert.False(json.GetProperty("excludeIgnored").GetBoolean());
    }

    [Theory]
    [InlineData("book=3JN&chapter=2")]
    [InlineData("book=Rev&minWords=200")]
    public async Task RandomWithNoMatchIsProblem(string query)
        => await HttpAssert.ProblemAsync(await _api.CreateClient().GetAsync($"/api/v1/verses/random?{query}"),
            HttpStatusCode.NotFound, "no-matching-verse");

    // ---- helpers ---------------------------------------------------------------------------

    private async Task<List<JsonElement>> WordsAsync(string reference)
    {
        var json = await HttpAssert.JsonAsync(await _api.CreateClient().GetAsync($"/api/v1/verses/{reference}"));
        return json.GetProperty("verse").GetProperty("words").EnumerateArray().ToList();
    }

    private async Task<Dictionary<string, int>> AreaVersionsAsync()
    {
        await using var conn = await fixture.Database.OpenAsync();
        await using var cmd = new NpgsqlCommand("""SELECT "Id", "Version" FROM "ContentAreas" """, conn);
        await using var reader = await cmd.ExecuteReaderAsync();
        var areas = new Dictionary<string, int>();
        while (await reader.ReadAsync())
        {
            areas[reader.GetString(0)] = reader.GetInt32(1);
        }

        return areas;
    }

    private async Task<List<string>> RefsAsync(int book)
    {
        await using var conn = await fixture.Database.OpenAsync();
        await using var cmd = new NpgsqlCommand("""SELECT "Ref" FROM "Verses" WHERE "BookId" = @b ORDER BY "Ref" """, conn);
        cmd.Parameters.AddWithValue("b", (short)book);
        await using var reader = await cmd.ExecuteReaderAsync();
        var refs = new List<string>();
        while (await reader.ReadAsync())
        {
            refs.Add(reader.GetInt32(0).ToString("D8"));
        }

        return refs;
    }

    private async Task<string> LargestVerseAsync()
    {
        await using var conn = await fixture.Database.OpenAsync();
        return (await TestPostgres.ScalarAsync<int>(conn, """SELECT "Ref" FROM "Verses" ORDER BY "TokenCount" DESC, "Ref" LIMIT 1""")).ToString("D8");
    }
}
