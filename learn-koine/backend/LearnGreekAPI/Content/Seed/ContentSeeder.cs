using System.Diagnostics;
using LearnGreekAPI.Models.Data.Content;
using Npgsql;
using NpgsqlTypes;

namespace LearnGreekAPI.Content.Seed;

public sealed record ContentSeedOptions
{
    /// <summary>Truncate the content tables and seed again (a new content version).</summary>
    public bool Reseed { get; init; }

    /// <summary>With <see cref="Reseed"/>: also delete the edit history. Local development only.</summary>
    public bool DiscardEdits { get; init; }

    /// <summary>Note stored on the release; defaults to a description of the sources.</summary>
    public string? Note { get; init; }
}

/// <summary>The seed refused to run (content present without --reseed, edits present without --discard-edits).</summary>
public sealed class ContentSeedRefusedException(string message) : InvalidOperationException(message);

/// <summary>
/// Seeds the content tables from <c>SR-usfm/</c> and <c>content-seed/</c> (content-schema.md
/// section 6). The whole seed is one transaction: on any error nothing is written. Rows are
/// built in memory by <see cref="ContentSeedBuilder"/> and written with binary <c>COPY</c>,
/// ids included, so the same inputs give the same ids on every run; identity sequences are
/// then moved past the highest id.
/// </summary>
public static class ContentSeeder
{
    /// <summary>
    /// Bump when a change to the seed logic changes what it writes, so test databases keyed
    /// by a hash of the inputs (LearnGreekAPI.IntegrationTests) are rebuilt.
    /// </summary>
    public const int LogicVersion = 1;

    /// <summary>The tables a reseed empties, children first. ContentReleases is kept so versions keep increasing.</summary>
    public static readonly string[] ContentTables =
    [
        "Tokens", "WordForms", "Verses", "Lemmas", "VocabularyDeckEntries", "VocabularyDecks", "VocabularyEntries",
        "WordListItems", "WordLists", "ParadigmCells", "Paradigms", "Parsings", "Books", "ContentAreas",
    ];

    private static readonly string[] IdentityTables = ["Verses", "Lemmas", "Parsings", "WordForms", "Tokens", "VocabularyEntries", "WordListItems"];

    /// <summary>Loads the inputs under <paramref name="sourceRoot"/> and seeds the database.</summary>
    public static async Task<ContentSeedReport> SeedAsync(
        string connectionString, string sourceRoot, ContentSeedOptions? options = null, CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        return await SeedAsync(connection, sourceRoot, options, cancellationToken);
    }

    /// <summary>Seeds through an open connection (which must not be in a transaction).</summary>
    public static async Task<ContentSeedReport> SeedAsync(
        NpgsqlConnection connection, string sourceRoot, ContentSeedOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new ContentSeedOptions();
        var inputs = SeedInputs.Load(sourceRoot);
        var (data, report) = ContentSeedBuilder.Build(inputs);
        await WriteAsync(connection, data, report, options, cancellationToken);
        return report;
    }

    /// <summary>Builds the rows and the report without touching a database.</summary>
    public static ContentSeedReport DryRun(string sourceRoot) => ContentSeedBuilder.Build(SeedInputs.Load(sourceRoot)).Report;

    private static async Task WriteAsync(NpgsqlConnection conn, ContentSeedData data, ContentSeedReport report, ContentSeedOptions options, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        await using var tx = await conn.BeginTransactionAsync(ct);

        // One seed at a time; also blocks edits while the seed runs.
        await Exec(conn, tx, "LOCK TABLE \"ContentReleases\", \"ContentEdits\" IN EXCLUSIVE MODE", ct);
        var releases = await Scalar(conn, tx, "SELECT count(*) FROM \"ContentReleases\"", ct);
        var edits = await Scalar(conn, tx, "SELECT count(*) FROM \"ContentEdits\"", ct);
        var contentRows = await Scalar(conn, tx, "SELECT (SELECT count(*) FROM \"Books\") + (SELECT count(*) FROM \"Tokens\") + (SELECT count(*) FROM \"VocabularyEntries\")", ct);

        if ((releases > 0 || contentRows > 0) && !options.Reseed)
        {
            throw new ContentSeedRefusedException(
                $"The content tables are already seeded ({releases} content release(s)). Pass --reseed to replace the content.");
        }

        if (options.Reseed)
        {
            if (edits > 0 && !options.DiscardEdits)
            {
                throw new ContentSeedRefusedException(
                    $"ContentEdits has {edits} row(s): a reseed would wipe edits made in the database. "
                    + "Pass --discard-edits as well only if losing them is intended (local development).");
            }

            var tables = options.DiscardEdits ? ContentTables.Append("ContentEdits") : ContentTables;
            await Exec(conn, tx, $"TRUNCATE {string.Join(", ", tables.Select(Quote))} RESTART IDENTITY", ct);
        }

        var note = options.Note ?? $"Seed from SR-usfm (Statistical Restoration Greek New Testament, CNTR 2022, CC BY 4.0) and content-seed formatVersion {SeedInputs.SupportedFormatVersion}; sources sha256 {report.SourceHash}";
        var now = DateTime.UtcNow;
        int version;
        await using (var cmd = new NpgsqlCommand("INSERT INTO \"ContentReleases\" (\"CreatedAt\", \"Kind\", \"Note\") VALUES (@at, 'seed', @note) RETURNING \"Version\"", conn, tx))
        {
            cmd.Parameters.AddWithValue("at", now);
            cmd.Parameters.AddWithValue("note", note);
            version = (int)(await cmd.ExecuteScalarAsync(ct))!;
        }

        await CopyAsync(conn, "ContentAreas", ["Id", "Version"], ContentSeedData.AreaIds, (w, id) =>
        {
            w.Write(id, NpgsqlDbType.Text);
            w.Write(version, NpgsqlDbType.Integer);
        }, ct);

        // Every content row: CreatedAt, UpdatedAt, UpdatedInVersion last.
        string[] Cols(params string[] c) => [.. c, "CreatedAt", "UpdatedAt", "UpdatedInVersion"];
        void Stamp(NpgsqlBinaryImporter w)
        {
            w.Write(now, NpgsqlDbType.TimestampTz);
            w.Write(now, NpgsqlDbType.TimestampTz);
            w.Write(version, NpgsqlDbType.Integer);
        }

        await CopyAsync(conn, "Books", Cols("Id", "UsfmCode", "OsisCode", "Name", "GreekTitle", "GreekShortTitle", "SortOrder", "ChapterCount"), data.Books, (w, b) =>
        {
            w.Write(b.Id, NpgsqlDbType.Smallint);
            w.Write(b.UsfmCode, NpgsqlDbType.Text);
            w.Write(b.OsisCode, NpgsqlDbType.Text);
            w.Write(b.Name, NpgsqlDbType.Text);
            w.Write(b.GreekTitle, NpgsqlDbType.Text);
            w.Write(b.GreekShortTitle, NpgsqlDbType.Text);
            w.Write(b.SortOrder, NpgsqlDbType.Smallint);
            w.Write(b.ChapterCount, NpgsqlDbType.Smallint);
            Stamp(w);
        }, ct);

        await CopyAsync(conn, "Parsings", Cols("Id", "Code", "PartOfSpeech", "Subtype", "Tense", "IsSecondForm", "Voice", "IsDeponent", "Mood", "Person", "Cases", "Number", "Genders", "Description"), data.Parsings, (w, p) =>
        {
            w.Write(p.Id, NpgsqlDbType.Integer);
            w.Write(p.Code, NpgsqlDbType.Text);
            w.Write(p.PartOfSpeech, NpgsqlDbType.Text);
            Text(w, p.Subtype);
            Text(w, p.Tense);
            w.Write(p.IsSecondForm, NpgsqlDbType.Boolean);
            Text(w, p.Voice);
            w.Write(p.IsDeponent, NpgsqlDbType.Boolean);
            Text(w, p.Mood);
            if (p.Person is null) w.WriteNull(); else w.Write(p.Person.Value, NpgsqlDbType.Smallint);
            TextArray(w, p.Cases);
            Text(w, p.Number);
            TextArray(w, p.Genders);
            w.Write(p.Description, NpgsqlDbType.Text);
            Stamp(w);
        }, ct);

        await CopyAsync(conn, "Lemmas", Cols("Id", "Text", "MatchKey", "FoldKey", "StrongNumber", "StrongSuffix", "PartOfSpeech", "Gloss", "Frequency"), data.Lemmas, (w, l) =>
        {
            w.Write(l.Id, NpgsqlDbType.Integer);
            w.Write(l.Text, NpgsqlDbType.Text);
            w.Write(l.MatchKey, NpgsqlDbType.Text);
            w.Write(l.FoldKey, NpgsqlDbType.Text);
            w.Write(l.StrongNumber, NpgsqlDbType.Integer);
            w.Write(l.StrongSuffix, NpgsqlDbType.Smallint);
            Text(w, l.PartOfSpeech);
            w.Write(l.Gloss, NpgsqlDbType.Text);
            w.Write(l.Frequency, NpgsqlDbType.Integer);
            Stamp(w);
        }, ct);

        await CopyAsync(conn, "Verses", Cols("Id", "BookId", "Chapter", "VerseNumber", "Ref", "Text", "TokenCount"), data.Verses, (w, v) =>
        {
            w.Write(v.Id, NpgsqlDbType.Integer);
            w.Write(v.BookId, NpgsqlDbType.Smallint);
            w.Write(v.Chapter, NpgsqlDbType.Smallint);
            w.Write(v.VerseNumber, NpgsqlDbType.Smallint);
            w.Write(v.Ref, NpgsqlDbType.Integer);
            w.Write(v.Text, NpgsqlDbType.Text);
            w.Write(v.TokenCount, NpgsqlDbType.Smallint);
            Stamp(w);
        }, ct);

        await CopyAsync(conn, "WordForms", Cols("Id", "Text", "MatchKey", "FoldKey", "LemmaId", "ParsingId", "Gloss", "Frequency"), data.WordForms, (w, f) =>
        {
            w.Write(f.Id, NpgsqlDbType.Integer);
            w.Write(f.Text, NpgsqlDbType.Text);
            w.Write(f.MatchKey, NpgsqlDbType.Text);
            w.Write(f.FoldKey, NpgsqlDbType.Text);
            w.Write(f.LemmaId, NpgsqlDbType.Integer);
            w.Write(f.ParsingId, NpgsqlDbType.Integer);
            Text(w, f.Gloss);
            w.Write(f.Frequency, NpgsqlDbType.Integer);
            Stamp(w);
        }, ct);

        await CopyAsync(conn, "Tokens", Cols("Id", "VerseId", "Position", "Text", "Prefix", "Suffix", "WordFormId", "Gloss", "SourceMorph", "SourceStrong"), data.Tokens, (w, t) =>
        {
            w.Write(t.Id, NpgsqlDbType.Bigint);
            w.Write(t.VerseId, NpgsqlDbType.Integer);
            w.Write(t.Position, NpgsqlDbType.Smallint);
            w.Write(t.Text, NpgsqlDbType.Text);
            w.Write(t.Prefix, NpgsqlDbType.Text);
            w.Write(t.Suffix, NpgsqlDbType.Text);
            w.Write(t.WordFormId, NpgsqlDbType.Integer);
            Text(w, t.Gloss);
            w.Write(t.SourceMorph, NpgsqlDbType.Text);
            w.Write(t.SourceStrong, NpgsqlDbType.Text);
            Stamp(w);
        }, ct);

        await CopyAsync(conn, "VocabularyEntries", Cols("Id", "Headword", "MatchKey", "FoldKey", "Gloss", "Frequency", "LemmaId", "SortOrder"), data.VocabularyEntries, (w, e) =>
        {
            w.Write(e.Id, NpgsqlDbType.Integer);
            w.Write(e.Headword, NpgsqlDbType.Text);
            w.Write(e.MatchKey, NpgsqlDbType.Text);
            w.Write(e.FoldKey, NpgsqlDbType.Text);
            w.Write(e.Gloss, NpgsqlDbType.Text);
            w.Write(e.Frequency, NpgsqlDbType.Integer);
            if (e.LemmaId is null) w.WriteNull(); else w.Write(e.LemmaId.Value, NpgsqlDbType.Integer);
            w.Write(e.SortOrder, NpgsqlDbType.Integer);
            Stamp(w);
        }, ct);

        await CopyAsync(conn, "VocabularyDecks", Cols("Id", "Kind", "Name", "Description", "BookId", "MinFrequency", "MaxFrequency", "SortOrder"), data.VocabularyDecks, (w, d) =>
        {
            w.Write(d.Id, NpgsqlDbType.Text);
            w.Write(d.Kind, NpgsqlDbType.Text);
            w.Write(d.Name, NpgsqlDbType.Text);
            w.Write(d.Description, NpgsqlDbType.Text);
            if (d.BookId is null) w.WriteNull(); else w.Write(d.BookId.Value, NpgsqlDbType.Smallint);
            if (d.MinFrequency is null) w.WriteNull(); else w.Write(d.MinFrequency.Value, NpgsqlDbType.Integer);
            if (d.MaxFrequency is null) w.WriteNull(); else w.Write(d.MaxFrequency.Value, NpgsqlDbType.Integer);
            w.Write(d.SortOrder, NpgsqlDbType.Smallint);
            Stamp(w);
        }, ct);

        await CopyAsync(conn, "VocabularyDeckEntries", Cols("DeckId", "EntryId", "BookFrequency", "SortOrder"), data.VocabularyDeckEntries, (w, e) =>
        {
            w.Write(e.DeckId, NpgsqlDbType.Text);
            w.Write(e.EntryId, NpgsqlDbType.Integer);
            if (e.BookFrequency is null) w.WriteNull(); else w.Write(e.BookFrequency.Value, NpgsqlDbType.Integer);
            w.Write(e.SortOrder, NpgsqlDbType.Integer);
            Stamp(w);
        }, ct);

        await CopyAsync(conn, "WordLists", Cols("Id", "Name", "Description", "Purpose"), data.WordLists, (w, l) =>
        {
            w.Write(l.Id, NpgsqlDbType.Text);
            w.Write(l.Name, NpgsqlDbType.Text);
            w.Write(l.Description, NpgsqlDbType.Text);
            w.Write(l.Purpose, NpgsqlDbType.Text);
            Stamp(w);
        }, ct);

        await CopyAsync(conn, "WordListItems", Cols("Id", "WordListId", "Text", "MatchKey", "Gloss", "ParsingId", "Data", "SortOrder"), data.WordListItems, (w, i) =>
        {
            w.Write(i.Id, NpgsqlDbType.Integer);
            w.Write(i.WordListId, NpgsqlDbType.Text);
            w.Write(i.Text, NpgsqlDbType.Text);
            w.Write(i.MatchKey, NpgsqlDbType.Text);
            Text(w, i.Gloss);
            if (i.ParsingId is null) w.WriteNull(); else w.Write(i.ParsingId.Value, NpgsqlDbType.Integer);
            if (i.Data is null) w.WriteNull(); else w.Write(i.Data, NpgsqlDbType.Jsonb);
            w.Write(i.SortOrder, NpgsqlDbType.Integer);
            Stamp(w);
        }, ct);

        await CopyAsync(conn, "Paradigms", Cols("Id", "Name", "Kind", "Tense", "Voice", "Mood", "IsSecondForm", "ExampleLemma", "RowAxis", "ColumnAxis", "SortOrder"), data.Paradigms, (w, p) =>
        {
            w.Write(p.Id, NpgsqlDbType.Text);
            w.Write(p.Name, NpgsqlDbType.Text);
            w.Write(p.Kind, NpgsqlDbType.Text);
            Text(w, p.Tense);
            Text(w, p.Voice);
            Text(w, p.Mood);
            w.Write(p.IsSecondForm, NpgsqlDbType.Boolean);
            w.Write(p.ExampleLemma, NpgsqlDbType.Text);
            w.Write(p.RowAxis, NpgsqlDbType.Text);
            w.Write(p.ColumnAxis, NpgsqlDbType.Text);
            w.Write(p.SortOrder, NpgsqlDbType.Smallint);
            Stamp(w);
        }, ct);

        await CopyAsync(conn, "ParadigmCells", Cols("ParadigmId", "RowKey", "ColumnKey", "Form", "Segments"), data.ParadigmCells, (w, c) =>
        {
            w.Write(c.ParadigmId, NpgsqlDbType.Text);
            w.Write(c.RowKey, NpgsqlDbType.Text);
            w.Write(c.ColumnKey, NpgsqlDbType.Text);
            w.Write(c.Form, NpgsqlDbType.Text);
            w.Write(c.Segments, NpgsqlDbType.Jsonb);
            Stamp(w);
        }, ct);

        foreach (var table in IdentityTables)
        {
            await Exec(conn, tx,
                $"SELECT setval(pg_get_serial_sequence('{Quote(table)}', 'Id'), COALESCE((SELECT max(\"Id\") FROM {Quote(table)}), 0) + 1, false)", ct);
        }

        // Bulk-loaded tables have no planner statistics until autovacuum gets to them, and without
        // them PostgreSQL picks plans that scan every token once per lemma. Analyse in the same
        // transaction so the API's first queries after the commit already have statistics, and a
        // failed seed leaves the old statistics in place.
        await Exec(conn, tx, $"ANALYZE {string.Join(", ", ContentTables.Append("ContentReleases").Select(Quote))}", ct);

        await tx.CommitAsync(ct);
        report.Analyzed = true;
        report.ContentVersion = version;
        report.Written = true;
        report.WriteTime = sw.Elapsed;
    }

    private static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";

    private static void Text(NpgsqlBinaryImporter w, string? value)
    {
        if (value is null) w.WriteNull(); else w.Write(value, NpgsqlDbType.Text);
    }

    private static void TextArray(NpgsqlBinaryImporter w, string[]? value)
    {
        if (value is null) w.WriteNull(); else w.Write(value, NpgsqlDbType.Array | NpgsqlDbType.Text);
    }

    private static async Task CopyAsync<T>(NpgsqlConnection conn, string table, string[] columns, IEnumerable<T> rows, Action<NpgsqlBinaryImporter, T> write, CancellationToken ct)
    {
        var sql = $"COPY {Quote(table)} ({string.Join(", ", columns.Select(Quote))}) FROM STDIN (FORMAT BINARY)";
        await using var importer = await conn.BeginBinaryImportAsync(sql, ct);
        foreach (var row in rows)
        {
            await importer.StartRowAsync(ct);
            write(importer, row);
        }

        await importer.CompleteAsync(ct);
    }

    private static async Task Exec(NpgsqlConnection conn, NpgsqlTransaction tx, string sql, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand(sql, conn, tx);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task<long> Scalar(NpgsqlConnection conn, NpgsqlTransaction tx, string sql, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand(sql, conn, tx);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync(ct), System.Globalization.CultureInfo.InvariantCulture);
    }
}
