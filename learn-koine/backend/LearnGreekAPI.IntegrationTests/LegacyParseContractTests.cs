using System.Text.Json;
using LearnGreekAPI.Content.Legacy;
using LearnGreekAPI.Content.Queries;
using LearnGreekAPI.Models;
using LearnGreekAPI.Tests.Content;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;

namespace LearnGreekAPI.IntegrationTests;

/// <summary>
/// Plan item C3.2: the <c>legacyParse</c> contract test of content-api.md 11.3, over every parsing and every token in
/// the seeded database, plus the hand-checked golden file. The predicates are <see cref="CompatibilityChecks"/>, the
/// C# port of the frontend's substring tests (5.4).
/// </summary>
[Collection(ContentApiCollection.Name)]
public class LegacyParseContractTests(ContentApiFixture fixture, ITestOutputHelper output)
{
    /// <summary>
    /// Tokens whose article, preposition or conjunction has no list item, as first observed in C3.2. The number may
    /// only go down (C8 can add the spellings to the lists).
    /// </summary>
    private static readonly Dictionary<string, int> MissingListItemThreshold = new()
    {
        ["article"] = 4,       // ἥ (T-NSF, 4 tokens)
        ["preposition"] = 19,  // χάριν 9, ἐναντίον 5, ἓν 5 (SR tags ἓν with lemma ἐν as a preposition)
        ["conjunction"] = 2,   // ἱνα, ὡσει (unaccented spellings in SR)
    };

    [Fact]
    public async Task EveryParsingSatisfiesTheFrontendChecks()
    {
        await using var services = TestPostgres.CreateServices(fixture.Database.ConnectionString);
        var db = services.GetRequiredService<AppDbContext>();
        var parsings = await db.Parsings.AsNoTracking().OrderBy(p => p.Id).ToListAsync();

        var failures = new List<string>();
        foreach (var p in parsings)
        {
            var description = LegacyParse.Describe(p);
            if (description.Length == 0 || description != p.Description)
            {
                failures.Add($"{p.Code}: stored description '{p.Description}' differs from '{description}'");
            }

            // Articles alone are judged on their own columns here (the fallback string); with list items, per token below.
            var article = p.PartOfSpeech == "article" ? LenientArticle.FromParsing(p) : null;
            var parse = LegacyParse.ForWord(p, article);
            failures.AddRange(CompatibilityChecks.Check(parse, p, article, p.Description).Select(f => $"{p.Code} '{parse}': {f}"));
        }

        output.WriteLine($"Parsings checked: {parsings.Count}");
        Assert.True(failures.Count == 0, string.Join("\n", failures.Take(50)));
        Assert.True(parsings.Count > 1000);
    }

    [Fact]
    public async Task EveryTokenAsTheVerseEndpointBuildsItSatisfiesTheFrontendChecks()
    {
        await using var services = TestPostgres.CreateServices(fixture.Database.ConnectionString);
        var db = services.GetRequiredService<AppDbContext>();
        var lists = await WordListLookup.LoadAllAsync(db, CancellationToken.None);

        var tokens = 0;
        var failures = new List<string>();
        var missing = new Dictionary<string, Dictionary<string, int>>();
        var articleNotInList = new Dictionary<string, int>();
        var byPartOfSpeech = new Dictionary<string, int>();

        var rows = VerseQueries.ProjectWords(db.Tokens.OrderBy(t => t.VerseId).ThenBy(t => t.Position)).AsAsyncEnumerable();
        await foreach (var row in rows)
        {
            tokens++;
            var pos = row.Parsing.PartOfSpeech;
            byPartOfSpeech[pos] = byPartOfSpeech.GetValueOrDefault(pos) + 1;
            var word = WordMapper.ToDto(row, lists);
            var article = pos == "article" ? lists.Article(row.MatchKey) ?? LenientArticle.FromParsing(row.Parsing) : null;

            foreach (var f in CompatibilityChecks.Check(word.LegacyParse, row.Parsing, article, word.Parsing.Description))
            {
                failures.Add($"form {row.FormId} '{row.Text}' {row.Parsing.Code} '{word.LegacyParse}': {f}");
            }

            if ((word.QuizGloss is not null) != (pos is "preposition" or "conjunction") || word.QuizGloss == string.Empty)
            {
                failures.Add($"form {row.FormId} '{row.Text}' {pos}: quizGloss '{word.QuizGloss}'");
            }

            if ((word.AcceptedParsing is not null) != (pos == "article"))
            {
                failures.Add($"form {row.FormId} '{row.Text}' {pos}: acceptedParsing presence");
            }

            if (WordListLookup.ListFor(pos) is not null && !lists.HasItem(pos, row.MatchKey))
            {
                var keys = missing.TryGetValue(pos, out var k) ? k : missing[pos] = [];
                keys[row.MatchKey] = keys.GetValueOrDefault(row.MatchKey) + 1;
            }

            // Not a failure: the lenient list may not contain the in-context analysis (vocative articles, for example).
            if (article is { FromList: true }
                && (!(row.Parsing.Cases ?? []).All(article.Cases.Contains)
                    || (row.Parsing.Number is { } n && !article.Numbers.Contains(n))
                    || !(row.Parsing.Genders ?? []).All(article.Genders.Contains)))
            {
                articleNotInList[row.Parsing.Code] = articleNotInList.GetValueOrDefault(row.Parsing.Code) + 1;
            }
        }

        output.WriteLine($"Tokens checked: {tokens:N0}");
        output.WriteLine("By part of speech: " + string.Join(", ", byPartOfSpeech.OrderByDescending(p => p.Value).Select(p => $"{p.Key} {p.Value:N0}")));
        foreach (var kind in MissingListItemThreshold.Keys)
        {
            var keys = missing.GetValueOrDefault(kind) ?? [];
            output.WriteLine($"{kind} tokens with no list item: {keys.Values.Sum()} ({string.Join(", ", keys.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}"))})");
        }

        output.WriteLine($"Article tokens whose in-context parsing the list item does not contain: {articleNotInList.Values.Sum()} "
            + $"({string.Join(", ", articleNotInList.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}"))})");

        Assert.True(failures.Count == 0, $"{failures.Count} failures:\n" + string.Join("\n", failures.Take(50)));
        Assert.Equal(137_361, tokens);
        foreach (var (kind, threshold) in MissingListItemThreshold)
        {
            var count = missing.GetValueOrDefault(kind)?.Values.Sum() ?? 0;
            Assert.True(count <= threshold, $"{count} {kind} tokens have no list item; the threshold is {threshold}.");
        }

        Assert.Empty(missing.Keys.Except(MissingListItemThreshold.Keys));
    }

    [Fact]
    public async Task GoldenWords()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "legacy-parse-golden.json");
        using var golden = JsonDocument.Parse(await File.ReadAllTextAsync(path));
        var entries = golden.RootElement.GetProperty("words").EnumerateArray().ToList();
        Assert.InRange(entries.Count, 30, 60);

        var client = fixture.Factory.CreateClient();
        var failures = new List<string>();
        foreach (var group in entries.GroupBy(e => e.GetProperty("ref").GetString()!))
        {
            var json = await HttpAssert.JsonAsync(await client.GetAsync($"/api/v1/verses/{group.Key}"));
            var words = json.GetProperty("verse").GetProperty("words").EnumerateArray().ToList();
            foreach (var e in group)
            {
                var position = e.GetProperty("position").GetInt32();
                var word = words[position - 1];
                Assert.Equal(position, word.GetProperty("position").GetInt32());
                var where = $"{group.Key} #{position}";
                Check(where, "text", e.GetProperty("text").GetString(), word.GetProperty("text").GetString());
                Check(where, "legacyParse", e.GetProperty("legacyParse").GetString(), word.GetProperty("legacyParse").GetString());
                if (e.TryGetProperty("quizGloss", out var quiz))
                {
                    Check(where, "quizGloss", quiz.GetString(), word.GetProperty("quizGloss").GetString());
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join("\n", failures));

        void Check(string where, string field, string? expected, string? actual)
        {
            if (expected != actual)
            {
                failures.Add($"{where} {field}: expected '{expected}', got '{actual}'");
            }
        }
    }
}
