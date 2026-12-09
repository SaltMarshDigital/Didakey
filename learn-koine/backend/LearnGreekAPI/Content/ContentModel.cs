using LearnGreekAPI.Models.Data.Content;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnGreekAPI.Content;

/// <summary>
/// EF Core configuration of the content tables, as specified in
/// <c>learn-koine/docs/design/content-schema.md</c> sections 2 to 4.
/// Called from <c>AppDbContext.OnModelCreating</c>.
/// </summary>
public static class ContentModel
{
    /// <summary>Name of the trigram index on <c>Lemmas.Gloss</c>.</summary>
    public const string LemmaGlossTrigramIndex = "IX_Lemmas_Gloss_trgm";

    public static void Configure(ModelBuilder modelBuilder)
    {
        // Trusted extension (PostgreSQL 13+): a database owner can create it without superuser.
        modelBuilder.HasPostgresExtension("pg_trgm");

        modelBuilder.Entity<Book>(b =>
        {
            b.Property(x => x.Id).ValueGeneratedNever();
            b.HasIndex(x => x.UsfmCode).IsUnique();
            b.HasIndex(x => x.OsisCode).IsUnique();
        });

        modelBuilder.Entity<Verse>(b =>
        {
            b.HasOne(x => x.Book).WithMany().HasForeignKey(x => x.BookId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.BookId, x.Chapter, x.VerseNumber }).IsUnique();
            b.HasIndex(x => x.Ref).IsUnique();
        });

        modelBuilder.Entity<Lemma>(b =>
        {
            b.Property(x => x.StrongSuffix).HasDefaultValue((short)0);
            b.HasIndex(x => new { x.Text, x.StrongNumber, x.StrongSuffix }).IsUnique();
            b.HasIndex(x => x.MatchKey);
            b.HasIndex(x => x.FoldKey);
            b.HasIndex(x => x.StrongNumber);
            b.HasIndex(x => x.Gloss)
                .HasDatabaseName(LemmaGlossTrigramIndex)
                .HasMethod("gin")
                .HasOperators("gin_trgm_ops");
            b.ToTable(t => CheckIn(t, "Lemmas", nameof(Lemma.PartOfSpeech), ContentVocabulary.PartsOfSpeech));
        });

        modelBuilder.Entity<Parsing>(b =>
        {
            b.Property(x => x.IsSecondForm).HasDefaultValue(false);
            b.Property(x => x.IsDeponent).HasDefaultValue(false);
            b.HasIndex(x => x.Code).IsUnique();
            b.HasIndex(x => new { x.PartOfSpeech, x.Tense, x.Voice, x.Mood });
            b.HasIndex(x => x.Cases).HasMethod("gin");
            b.HasIndex(x => x.Genders).HasMethod("gin");
            b.ToTable(t =>
            {
                CheckIn(t, "Parsings", nameof(Parsing.PartOfSpeech), ContentVocabulary.PartsOfSpeech);
                CheckIn(t, "Parsings", nameof(Parsing.Subtype), ContentVocabulary.Subtypes);
                CheckIn(t, "Parsings", nameof(Parsing.Tense), ContentVocabulary.Tenses);
                CheckIn(t, "Parsings", nameof(Parsing.Voice), ContentVocabulary.Voices);
                CheckIn(t, "Parsings", nameof(Parsing.Mood), ContentVocabulary.Moods);
                CheckIn(t, "Parsings", nameof(Parsing.Number), ContentVocabulary.Numbers);
                CheckSubset(t, "Parsings", nameof(Parsing.Cases), ContentVocabulary.Cases);
                CheckSubset(t, "Parsings", nameof(Parsing.Genders), ContentVocabulary.Genders);
                t.HasCheckConstraint("CK_Parsings_Person", "\"Person\" BETWEEN 1 AND 3");
            });
        });

        modelBuilder.Entity<WordForm>(b =>
        {
            b.HasOne(x => x.Lemma).WithMany().HasForeignKey(x => x.LemmaId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Parsing).WithMany().HasForeignKey(x => x.ParsingId).OnDelete(DeleteBehavior.Restrict);
            // The unique index leads with MatchKey, so it also serves MatchKey look-ups;
            // no separate MatchKey index.
            b.HasIndex(x => new { x.MatchKey, x.LemmaId, x.ParsingId }).IsUnique();
            b.HasIndex(x => x.FoldKey);
            // LemmaId and ParsingId get their indexes from the foreign keys.
        });

        modelBuilder.Entity<Token>(b =>
        {
            b.HasOne(x => x.Verse).WithMany().HasForeignKey(x => x.VerseId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.WordForm).WithMany().HasForeignKey(x => x.WordFormId).OnDelete(DeleteBehavior.Restrict);
            b.Property(x => x.Prefix).HasDefaultValue(string.Empty);
            b.Property(x => x.Suffix).HasDefaultValue(string.Empty);
            // Covers the VerseId foreign key as well.
            b.HasIndex(x => new { x.VerseId, x.Position }).IsUnique();
        });

        modelBuilder.Entity<VocabularyEntry>(b =>
        {
            b.HasOne(x => x.Lemma).WithMany().HasForeignKey(x => x.LemmaId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => x.Headword).IsUnique();
            b.HasIndex(x => x.MatchKey);
            b.HasIndex(x => x.FoldKey);
        });

        modelBuilder.Entity<VocabularyDeck>(b =>
        {
            b.HasOne(x => x.Book).WithMany().HasForeignKey(x => x.BookId).OnDelete(DeleteBehavior.Restrict);
            b.ToTable(t => CheckIn(t, "VocabularyDecks", nameof(VocabularyDeck.Kind), ContentVocabulary.DeckKinds));
        });

        modelBuilder.Entity<VocabularyDeckEntry>(b =>
        {
            b.HasKey(x => new { x.DeckId, x.EntryId });
            b.HasOne(x => x.Deck).WithMany(d => d.Entries).HasForeignKey(x => x.DeckId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Entry).WithMany().HasForeignKey(x => x.EntryId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<WordList>(b =>
        {
            b.ToTable(t => CheckIn(t, "WordLists", nameof(WordList.Purpose), ContentVocabulary.WordListPurposes));
        });

        modelBuilder.Entity<WordListItem>(b =>
        {
            b.HasOne(x => x.WordList).WithMany(l => l.Items).HasForeignKey(x => x.WordListId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Parsing).WithMany().HasForeignKey(x => x.ParsingId).OnDelete(DeleteBehavior.Restrict);
            b.Property(x => x.Data).HasColumnType("jsonb");
            b.HasIndex(x => new { x.WordListId, x.MatchKey }).IsUnique();
        });

        modelBuilder.Entity<Paradigm>(b =>
        {
            b.ToTable(t =>
            {
                CheckIn(t, "Paradigms", nameof(Paradigm.Kind), ContentVocabulary.ParadigmKinds);
                CheckIn(t, "Paradigms", nameof(Paradigm.Tense), ContentVocabulary.Tenses);
                CheckIn(t, "Paradigms", nameof(Paradigm.Voice), ContentVocabulary.Voices);
                CheckIn(t, "Paradigms", nameof(Paradigm.Mood), ContentVocabulary.Moods);
                CheckIn(t, "Paradigms", nameof(Paradigm.RowAxis), ContentVocabulary.ParadigmAxes);
                CheckIn(t, "Paradigms", nameof(Paradigm.ColumnAxis), ContentVocabulary.ParadigmAxes);
            });
        });

        modelBuilder.Entity<ParadigmCell>(b =>
        {
            b.HasKey(x => new { x.ParadigmId, x.RowKey, x.ColumnKey });
            b.HasOne(x => x.Paradigm).WithMany(p => p.Cells).HasForeignKey(x => x.ParadigmId).OnDelete(DeleteBehavior.Cascade);
            b.Property(x => x.Segments).HasColumnType("jsonb");
        });

        modelBuilder.Entity<ContentRelease>(b =>
        {
            b.HasKey(x => x.Version);
            b.ToTable(t => CheckIn(t, "ContentReleases", nameof(ContentRelease.Kind), ContentVocabulary.ReleaseKinds));
        });

        modelBuilder.Entity<ContentArea>(b =>
        {
            b.ToTable(t => CheckIn(t, "ContentAreas", nameof(ContentArea.Id), ContentVocabulary.AreaIds));
        });

        modelBuilder.Entity<ContentEdit>(b =>
        {
            b.HasOne(x => x.Release).WithMany().HasForeignKey(x => x.ContentVersion).OnDelete(DeleteBehavior.Restrict);
            // Deleting an account keeps its edits in the log, unattributed.
            b.HasOne(x => x.EditedByUser).WithMany().HasForeignKey(x => x.EditedByUserId).OnDelete(DeleteBehavior.SetNull);
            b.HasOne(x => x.RevertsEdit).WithMany().HasForeignKey(x => x.RevertsEditId).OnDelete(DeleteBehavior.Restrict);
            b.Property(x => x.OldValue).HasColumnType("jsonb");
            b.Property(x => x.NewValue).HasColumnType("jsonb");
            b.HasIndex(x => new { x.TableName, x.RowId, x.EditedAt });
            b.ToTable(t => CheckIn(t, "ContentEdits", nameof(ContentEdit.Operation), ContentVocabulary.EditOperations));
        });
    }

    /// <summary>Check that a text column holds one of the allowed values (or is null).</summary>
    private static void CheckIn<T>(TableBuilder<T> t, string table, string column, string[] values) where T : class
        => t.HasCheckConstraint($"CK_{table}_{column}", $"\"{column}\" IN ({SqlList(values)})");

    /// <summary>Check that every element of a <c>text[]</c> column is an allowed value (or the column is null).</summary>
    private static void CheckSubset<T>(TableBuilder<T> t, string table, string column, string[] values) where T : class
        => t.HasCheckConstraint($"CK_{table}_{column}", $"\"{column}\" <@ ARRAY[{SqlList(values)}]::text[]");

    private static string SqlList(string[] values)
        => string.Join(", ", values.Select(v => "'" + v.Replace("'", "''") + "'"));
}
