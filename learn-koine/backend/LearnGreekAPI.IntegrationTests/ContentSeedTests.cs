using System.Text.Json;
using LearnGreekAPI.Content.Seed;
using Npgsql;

namespace LearnGreekAPI.IntegrationTests;

/// <summary>Plan item C2: the content seed on PostgreSQL with the full real sources.</summary>
[Collection(SeededDatabaseCollection.Name)]
public class ContentSeedTests(SeededDatabaseFixture fixture)
{
    /// <summary>Rows per table after one seed. Design estimates and the reasons for differences are in the C2 pull request.</summary>
    public static TheoryData<string, long> ExpectedRows => new()
    {
        { "ContentReleases", 1 },
        { "ContentAreas", 4 },
        { "Books", 27 },
        { "Verses", 7914 },
        { "Tokens", 137361 },
        { "Lemmas", 5520 },
        { "Parsings", 1132 },
        { "WordForms", 20021 },
        { "VocabularyEntries", 5403 },
        { "VocabularyDecks", 30 },
        { "VocabularyDeckEntries", 2542 },
        { "WordLists", 6 },
        { "WordListItems", 754 },
        { "Paradigms", 23 },
        { "ParadigmCells", 138 },
        { "ContentEdits", 0 },
    };

    [Theory]
    [MemberData(nameof(ExpectedRows))]
    public async Task RowCounts(string table, long expected)
    {
        await using var conn = await fixture.OpenAsync();
        Assert.Equal(expected, await TestPostgres.ScalarAsync<long>(conn, $"SELECT count(*) FROM {TestPostgres.Quote(table)}"));
    }

    // Each check aggregates once and joins, never a subquery per row: right after a bulk load the
    // planner has no statistics and a correlated count can scan all tokens once per lemma.
    [Theory]
    [InlineData("every foreign key is validated", "SELECT count(*) FROM pg_constraint WHERE contype = 'f' AND NOT convalidated")]
    [InlineData("verse token counts", "SELECT count(*) FROM \"Verses\" v LEFT JOIN (SELECT \"VerseId\", count(*) AS n FROM \"Tokens\" GROUP BY \"VerseId\") t ON t.\"VerseId\" = v.\"Id\" WHERE v.\"TokenCount\" <> COALESCE(t.n, 0)")]
    [InlineData("token positions 1..n", "SELECT count(*) FROM (SELECT \"VerseId\" FROM \"Tokens\" GROUP BY \"VerseId\" HAVING min(\"Position\") <> 1 OR max(\"Position\") <> count(*)) x")]
    [InlineData("verse text rebuilt from tokens", "SELECT count(*) FROM \"Verses\" v LEFT JOIN (SELECT \"VerseId\", string_agg(\"Prefix\" || \"Text\" || \"Suffix\", ' ' ORDER BY \"Position\") AS text FROM \"Tokens\" GROUP BY \"VerseId\") t ON t.\"VerseId\" = v.\"Id\" WHERE v.\"Text\" IS DISTINCT FROM t.text")]
    [InlineData("verse refs", "SELECT count(*) FROM \"Verses\" WHERE \"Ref\" <> \"BookId\" * 1000000 + \"Chapter\" * 1000 + \"VerseNumber\"")]
    [InlineData("lemma frequencies", "SELECT count(*) FROM \"Lemmas\" l LEFT JOIN (SELECT f.\"LemmaId\", count(*) AS n FROM \"Tokens\" t JOIN \"WordForms\" f ON f.\"Id\" = t.\"WordFormId\" GROUP BY f.\"LemmaId\") c ON c.\"LemmaId\" = l.\"Id\" WHERE l.\"Frequency\" <> COALESCE(c.n, 0)")]
    [InlineData("word form frequencies", "SELECT count(*) FROM \"WordForms\" f LEFT JOIN (SELECT \"WordFormId\", count(*) AS n FROM \"Tokens\" GROUP BY \"WordFormId\") c ON c.\"WordFormId\" = f.\"Id\" WHERE f.\"Frequency\" <> COALESCE(c.n, 0)")]
    [InlineData("book chapter counts", "SELECT count(*) FROM \"Books\" b LEFT JOIN (SELECT \"BookId\", max(\"Chapter\") AS n FROM \"Verses\" GROUP BY \"BookId\") v ON v.\"BookId\" = b.\"Id\" WHERE b.\"ChapterCount\" IS DISTINCT FROM v.n")]
    [InlineData("areas at the release version", "SELECT count(*) FROM \"ContentAreas\" WHERE \"Version\" <> (SELECT max(\"Version\") FROM \"ContentReleases\")")]
    [InlineData("rows stamped with the release version", "SELECT (SELECT count(*) FROM \"Tokens\" WHERE \"UpdatedInVersion\" <> 1) + (SELECT count(*) FROM \"Lemmas\" WHERE \"UpdatedInVersion\" <> 1)")]
    [InlineData("word form gloss only when it differs", "SELECT count(*) FROM \"WordForms\" f JOIN \"Lemmas\" l ON l.\"Id\" = f.\"LemmaId\" WHERE f.\"Gloss\" = l.\"Gloss\"")]
    [InlineData("descriptions filled", "SELECT count(*) FROM \"Parsings\" WHERE \"Description\" = ''")]
    [InlineData("content tables analysed by the seed", "SELECT count(*) FROM unnest(ARRAY['Tokens', 'WordForms', 'Lemmas', 'Verses']) AS t(name) WHERE NOT EXISTS (SELECT 1 FROM pg_stats s WHERE s.schemaname = 'public' AND s.tablename = t.name)")]
    [InlineData("Greek text is NFC", "SELECT (SELECT count(*) FROM \"Tokens\" WHERE \"Text\" IS NOT NFC NORMALIZED) + (SELECT count(*) FROM \"VocabularyEntries\" WHERE \"Headword\" IS NOT NFC NORMALIZED) + (SELECT count(*) FROM \"Lemmas\" WHERE \"Text\" IS NOT NFC NORMALIZED)")]
    public async Task Integrity(string what, string sqlCountingViolations)
    {
        await using var conn = await fixture.OpenAsync();
        Assert.True(await TestPostgres.ScalarAsync<long>(conn, sqlCountingViolations) == 0, what);
    }

    [Fact]
    public async Task EveryContentForeignKeyExists()
    {
        await using var conn = await fixture.OpenAsync();
        var fks = new List<string>();
        await using (var cmd = new NpgsqlCommand("SELECT conrelid::regclass::text || '→' || confrelid::regclass::text FROM pg_constraint WHERE contype = 'f'", conn))
        await using (var r = await cmd.ExecuteReaderAsync())
        {
            while (await r.ReadAsync())
            {
                fks.Add(r.GetString(0));
            }
        }

        foreach (var expected in new[]
        {
            "\"Verses\"→\"Books\"", "\"Tokens\"→\"Verses\"", "\"Tokens\"→\"WordForms\"", "\"WordForms\"→\"Lemmas\"",
            "\"WordForms\"→\"Parsings\"", "\"VocabularyEntries\"→\"Lemmas\"", "\"VocabularyDeckEntries\"→\"VocabularyDecks\"",
            "\"VocabularyDeckEntries\"→\"VocabularyEntries\"", "\"VocabularyDecks\"→\"Books\"", "\"WordListItems\"→\"WordLists\"",
            "\"WordListItems\"→\"Parsings\"", "\"ParadigmCells\"→\"Paradigms\"",
        })
        {
            Assert.Contains(expected, fks);
        }
    }

    private async Task<(string Code, string Description)> TokenParsingAsync(int reference, int position)
    {
        await using var conn = await fixture.OpenAsync();
        await using var cmd = new NpgsqlCommand(
            """
            SELECT p."Code", p."Description" FROM "Tokens" t
            JOIN "Verses" v ON v."Id" = t."VerseId" JOIN "WordForms" f ON f."Id" = t."WordFormId" JOIN "Parsings" p ON p."Id" = f."ParsingId"
            WHERE v."Ref" = @ref AND t."Position" = @pos
            """, conn);
        cmd.Parameters.AddWithValue("ref", reference);
        cmd.Parameters.AddWithValue("pos", (short)position);
        await using var r = await cmd.ExecuteReaderAsync();
        Assert.True(await r.ReadAsync(), $"no token {reference} #{position}");
        return (r.GetString(0), r.GetString(1));
    }

    [Fact]
    public async Task Matthew1v1JesusIsGenitive()
    {
        var (code, description) = await TokenParsingAsync(40001001, 3);
        Assert.Equal("N-GSM-P", code);
        Assert.Equal("Noun, genitive, singular, masculine, Person", description);
    }

    [Fact]
    public async Task Matthew1v21ArticleIsAccusativeInContext()
    {
        // "καλέσεις τὸ ὄνομα αὐτοῦ": the lexicon's single entry for τὸ is nominative-or-accusative.
        var (code, description) = await TokenParsingAsync(40001021, 6);
        Assert.Equal("T-ASN", code);
        Assert.Equal("definite article, accusative, singular, neuter", description);
    }

    [Fact]
    public async Task VerseTextAndOmittedVerses()
    {
        await using var conn = await fixture.OpenAsync();
        Assert.Equal("Ἐν ἀρχῇ ἦν ὁ λόγος, καὶ ὁ λόγος ἦν πρὸς τὸν ˚Θεόν, καὶ ˚Θεὸς ἦν ὁ λόγος.",
            await TestPostgres.ScalarAsync<string>(conn, "SELECT \"Text\" FROM \"Verses\" WHERE \"Ref\" = 43001001"));
        Assert.Equal(0L, await TestPostgres.ScalarAsync<long>(conn, "SELECT count(*) FROM \"Verses\" WHERE \"Ref\" = 40017021"));
        Assert.Equal(1L, await TestPostgres.ScalarAsync<long>(conn, "SELECT count(*) FROM \"Verses\" WHERE \"Ref\" = 40017022"));
    }

    [Fact]
    public async Task DeckIdsAreTheIdsTheFrontendSaves()
    {
        // learn-koine/src/Vocabulary/VocabularyCategory.js: the three frequency bands, then
        // `book:${encodeURIComponent(bookName)}:rare-25-49` for every key of bookRareWords.
        var path = Path.Combine(fixture.SourceRoot, "learn-koine", "src", "greek_text", "bookRareWords.generated.json");
        using var doc = JsonDocument.Parse(await File.ReadAllBytesAsync(path));
        var expected = new List<string> { "general:most-common", "general:more-common", "general:common" };
        expected.AddRange(doc.RootElement.EnumerateObject().Select(p => $"book:{p.Name.Replace(" ", "%20")}:rare-25-49"));

        await using var conn = await fixture.OpenAsync();
        var actual = new List<string>();
        await using var cmd = new NpgsqlCommand("SELECT \"Id\" FROM \"VocabularyDecks\" ORDER BY \"SortOrder\"", conn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            actual.Add(r.GetString(0));
        }

        Assert.Equal(expected, actual);
        Assert.Contains("book:1%20Corinthians:rare-25-49", actual);
    }

    [Theory]
    [InlineData("preposition", "prepositions", "preposition-token-no-list-item")]
    [InlineData("conjunction", "conjunctions", "conjunction-token-no-list-item")]
    [InlineData("article", "articles", "article-token-no-list-item")]
    public async Task EveryTokenOfAListPartOfSpeechHasAListItemOrIsReported(string partOfSpeech, string list, string category)
    {
        var report = fixture.SeedReport ?? ContentSeeder.DryRun(fixture.SourceRoot);
        var reported = report.Items.GetValueOrDefault(category) ?? [];

        await using var conn = await fixture.OpenAsync();
        await using var cmd = new NpgsqlCommand(
            """
            SELECT DISTINCT f."MatchKey" FROM "Tokens" t
            JOIN "WordForms" f ON f."Id" = t."WordFormId" JOIN "Parsings" p ON p."Id" = f."ParsingId"
            WHERE p."PartOfSpeech" = @pos
              AND NOT EXISTS (SELECT 1 FROM "WordListItems" i WHERE i."WordListId" = @list AND i."MatchKey" = f."MatchKey")
            """, conn);
        cmd.Parameters.AddWithValue("pos", partOfSpeech);
        cmd.Parameters.AddWithValue("list", list);
        var missing = new List<string>();
        await using (var r = await cmd.ExecuteReaderAsync())
        {
            while (await r.ReadAsync())
            {
                missing.Add(r.GetString(0));
            }
        }

        foreach (var key in missing)
        {
            Assert.Contains(reported, item => item.StartsWith(key + " (", StringComparison.Ordinal));
        }

        Assert.Equal(missing.Count, reported.Count);
    }

    [Fact]
    public async Task ArticleListItemsCarryTheirAmbiguity()
    {
        await using var conn = await fixture.OpenAsync();
        Assert.Equal("T-NASN", await TestPostgres.ScalarAsync<string>(conn,
            "SELECT p.\"Code\" FROM \"WordListItems\" i JOIN \"Parsings\" p ON p.\"Id\" = i.\"ParsingId\" WHERE i.\"WordListId\" = 'articles' AND i.\"MatchKey\" = 'τό'"));
        var data = await TestPostgres.ScalarAsync<string>(conn,
            "SELECT \"Data\"::text FROM \"WordListItems\" WHERE \"WordListId\" = 'articles' AND \"MatchKey\" = 'τό'");
        Assert.Equal("{\"case\":[\"nominative\",\"accusative\"],\"number\":\"singular\",\"gender\":[\"neuter\"]} definite article",
            LearnGreekAPI.Content.Legacy.LegacyParse.ForArticle(data));
    }
}
