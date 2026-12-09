using System.Text;
using LearnGreekAPI.Content.Seed;
using Npgsql;

namespace LearnGreekAPI.IntegrationTests;

/// <summary>Plan item C2: determinism, the reseed guards and the single transaction, each on fresh databases.</summary>
public class SeedRunTests
{
    private static readonly string SourceRoot = SeededDatabaseFixture.FindSourceRoot();

    /// <summary>Tables compared for determinism; timestamps are left out (they record when the seed ran).</summary>
    private static readonly string[] Tables = [.. ContentSeeder.ContentTables, "ContentReleases"];

    private static async Task<Dictionary<string, string>> ChecksumsAsync(NpgsqlConnection conn)
    {
        var result = new Dictionary<string, string>();
        foreach (var table in Tables)
        {
            var columns = new List<string>();
            await using (var cmd = new NpgsqlCommand(
                "SELECT column_name FROM information_schema.columns WHERE table_schema = 'public' AND table_name = @t AND column_name NOT IN ('CreatedAt', 'UpdatedAt') ORDER BY ordinal_position", conn))
            {
                cmd.Parameters.AddWithValue("t", table);
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    columns.Add(TestPostgres.Quote(r.GetString(0)));
                }
            }

            var row = $"ROW({string.Join(", ", columns)})::text";
            result[table] = await TestPostgres.ScalarAsync<string>(conn,
                $"SELECT count(*)::text || ':' || coalesce(md5(string_agg({row}, E'\\n' ORDER BY {row})), '') FROM {TestPostgres.Quote(table)}");
        }

        return result;
    }

    [Fact]
    public async Task SameInputsGiveTheSameRowsAndIds()
    {
        await using var a = await TemporaryDatabase.CreateAsync("det_a");
        await using var b = await TemporaryDatabase.CreateAsync("det_b");
        await ContentSeeder.SeedAsync(a.ConnectionString, SourceRoot);
        await ContentSeeder.SeedAsync(b.ConnectionString, SourceRoot);

        await using var ca = await a.OpenAsync();
        await using var cb = await b.OpenAsync();
        var sa = await ChecksumsAsync(ca);
        var sb = await ChecksumsAsync(cb);
        Assert.Equal(sa, sb);
        Assert.StartsWith("137361:", sa["Tokens"]);
    }

    [Fact]
    public async Task GuardsReseedAndTransaction()
    {
        await using var db = await TemporaryDatabase.CreateAsync("guards");
        var first = await ContentSeeder.SeedAsync(db.ConnectionString, SourceRoot);
        Assert.Equal(1, first.ContentVersion);
        await using var conn = await db.OpenAsync();
        var checksums = await ChecksumsAsync(conn);

        // Already seeded: refused without --reseed, nothing changes.
        await Assert.ThrowsAsync<ContentSeedRefusedException>(() => ContentSeeder.SeedAsync(db.ConnectionString, SourceRoot));
        Assert.Equal(checksums, await ChecksumsAsync(conn));

        // An edit exists: --reseed is refused without --discard-edits.
        await TestPostgres.ExecAsync(conn,
            "INSERT INTO \"ContentEdits\" (\"ContentVersion\", \"TableName\", \"RowId\", \"Operation\", \"EditedAt\", \"Reason\") VALUES (1, 'Lemmas', '1', 'update', now(), 'test edit')");
        var refused = await Assert.ThrowsAsync<ContentSeedRefusedException>(
            () => ContentSeeder.SeedAsync(db.ConnectionString, SourceRoot, new ContentSeedOptions { Reseed = true }));
        Assert.Contains("--discard-edits", refused.Message);
        Assert.Equal(1L, await TestPostgres.ScalarAsync<long>(conn, "SELECT count(*) FROM \"ContentEdits\""));
        Assert.Equal(checksums, await ChecksumsAsync(conn));

        // A failure part-way through (the last table) rolls everything back, truncation included.
        await TestPostgres.ExecAsync(conn, """
            CREATE FUNCTION fail_seed() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'injected failure'; END $$;
            CREATE TRIGGER fail_seed BEFORE INSERT ON "ParadigmCells" FOR EACH ROW EXECUTE FUNCTION fail_seed();
            """);
        var failure = await Assert.ThrowsAsync<PostgresException>(
            () => ContentSeeder.SeedAsync(db.ConnectionString, SourceRoot, new ContentSeedOptions { Reseed = true, DiscardEdits = true }));
        Assert.Contains("injected failure", failure.MessageText);
        Assert.Equal(checksums, await ChecksumsAsync(conn));
        Assert.Equal(1L, await TestPostgres.ScalarAsync<long>(conn, "SELECT count(*) FROM \"ContentEdits\""));
        await TestPostgres.ExecAsync(conn, "DROP TRIGGER fail_seed ON \"ParadigmCells\"; DROP FUNCTION fail_seed();");

        // --reseed --discard-edits: a new version, same content, ids from 1 again, edits gone.
        var second = await ContentSeeder.SeedAsync(db.ConnectionString, SourceRoot, new ContentSeedOptions { Reseed = true, DiscardEdits = true });
        // Version is an identity column: the rolled-back attempt used a number, so versions may have gaps.
        Assert.True(second.ContentVersion > first.ContentVersion);
        Assert.Equal(0L, await TestPostgres.ScalarAsync<long>(conn, "SELECT count(*) FROM \"ContentEdits\""));
        Assert.Equal(2L, await TestPostgres.ScalarAsync<long>(conn, "SELECT count(*) FROM \"ContentReleases\""));
        Assert.Equal(0L, await TestPostgres.ScalarAsync<long>(conn, "SELECT count(*) FROM \"ContentAreas\" WHERE \"Version\" <> " + second.ContentVersion));
        var after = await ChecksumsAsync(conn);
        foreach (var table in new[] { "Books", "Verses", "Parsings" })
        {
            // Same rows apart from UpdatedInVersion, so compare counts and ids.
            Assert.Equal(checksums[table].Split(':')[0], after[table].Split(':')[0]);
        }

        Assert.Equal(1L, await TestPostgres.ScalarAsync<long>(conn, "SELECT min(\"Id\") FROM \"Tokens\""));
        Assert.Equal(137361L, await TestPostgres.ScalarAsync<long>(conn, "SELECT max(\"Id\") FROM \"Tokens\""));

        // Identity sequences continue after the seeded ids, so an editor's insert gets a fresh id.
        var newId = await TestPostgres.ScalarAsync<int>(conn,
            "INSERT INTO \"Lemmas\" (\"Text\", \"MatchKey\", \"FoldKey\", \"StrongNumber\", \"Gloss\", \"Frequency\", \"CreatedAt\", \"UpdatedAt\", \"UpdatedInVersion\") VALUES ('x', 'x', 'x', 1, '', 0, now(), now(), 1) RETURNING \"Id\"");
        Assert.Equal(5521, newId);
    }

    [Fact]
    public async Task CommandLineRefusesASecondSeed()
    {
        await using var db = await TemporaryDatabase.CreateAsync("cli");
        var output = new StringWriter();
        var error = new StringWriter();
        Assert.Equal(0, await SeedContentCommand.RunAsync(["--seed-content", "--source", SourceRoot], db.ConnectionString, output, error));
        Assert.Contains("Content seeded: version 1.", output.ToString());
        Assert.Contains("Tokens: 137,361", output.ToString());

        Assert.Equal(3, await SeedContentCommand.RunAsync(["--seed-content", "--source", SourceRoot], db.ConnectionString, output, error));
        Assert.Contains("--reseed", error.ToString());
        Assert.Equal(2, await SeedContentCommand.RunAsync(["--seed-content", "--source", SourceRoot, "--discard-edits"], db.ConnectionString, output, new StringWriter()));
    }
}
