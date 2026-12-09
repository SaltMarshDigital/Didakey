using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LearnGreekAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddContentTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Plan item C2: content tables of content-schema.md sections 2 to 4.
            // Purely additive: creates new tables, indexes and constraints only and
            // does not touch Users or VerseScores (ContentEdits only references Users).
            // pg_trgm is a trusted extension, so the database owner can create it
            // without superuser rights (PostgreSQL 13 and later).
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,");

            migrationBuilder.CreateTable(
                name: "Books",
                columns: table => new
                {
                    Id = table.Column<short>(type: "smallint", nullable: false),
                    UsfmCode = table.Column<string>(type: "text", nullable: false),
                    OsisCode = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    GreekTitle = table.Column<string>(type: "text", nullable: false),
                    GreekShortTitle = table.Column<string>(type: "text", nullable: false),
                    SortOrder = table.Column<short>(type: "smallint", nullable: false),
                    ChapterCount = table.Column<short>(type: "smallint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedInVersion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Books", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ContentAreas",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContentAreas", x => x.Id);
                    table.CheckConstraint("CK_ContentAreas_Id", "\"Id\" IN ('text', 'vocabulary', 'grammar', 'all')");
                });

            migrationBuilder.CreateTable(
                name: "ContentReleases",
                columns: table => new
                {
                    Version = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Kind = table.Column<string>(type: "text", nullable: false),
                    Note = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContentReleases", x => x.Version);
                    table.CheckConstraint("CK_ContentReleases_Kind", "\"Kind\" IN ('seed', 'edit')");
                });

            migrationBuilder.CreateTable(
                name: "Lemmas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Text = table.Column<string>(type: "text", nullable: false),
                    MatchKey = table.Column<string>(type: "text", nullable: false),
                    FoldKey = table.Column<string>(type: "text", nullable: false),
                    StrongNumber = table.Column<int>(type: "integer", nullable: false),
                    StrongSuffix = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    PartOfSpeech = table.Column<string>(type: "text", nullable: true),
                    Gloss = table.Column<string>(type: "text", nullable: false),
                    Frequency = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedInVersion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Lemmas", x => x.Id);
                    table.CheckConstraint("CK_Lemmas_PartOfSpeech", "\"PartOfSpeech\" IN ('noun', 'adjective', 'article', 'pronoun', 'verb', 'adverb', 'conjunction', 'preposition', 'particle', 'interjection', 'indeclinable')");
                });

            migrationBuilder.CreateTable(
                name: "Paradigms",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Kind = table.Column<string>(type: "text", nullable: false),
                    Tense = table.Column<string>(type: "text", nullable: true),
                    Voice = table.Column<string>(type: "text", nullable: true),
                    Mood = table.Column<string>(type: "text", nullable: true),
                    IsSecondForm = table.Column<bool>(type: "boolean", nullable: false),
                    ExampleLemma = table.Column<string>(type: "text", nullable: false),
                    RowAxis = table.Column<string>(type: "text", nullable: false),
                    ColumnAxis = table.Column<string>(type: "text", nullable: false),
                    SortOrder = table.Column<short>(type: "smallint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedInVersion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Paradigms", x => x.Id);
                    table.CheckConstraint("CK_Paradigms_ColumnAxis", "\"ColumnAxis\" IN ('person', 'number', 'case', 'gender')");
                    table.CheckConstraint("CK_Paradigms_Kind", "\"Kind\" IN ('verb', 'noun', 'article', 'pronoun')");
                    table.CheckConstraint("CK_Paradigms_Mood", "\"Mood\" IN ('indicative', 'subjunctive', 'optative', 'imperative', 'infinitive', 'participle')");
                    table.CheckConstraint("CK_Paradigms_RowAxis", "\"RowAxis\" IN ('person', 'number', 'case', 'gender')");
                    table.CheckConstraint("CK_Paradigms_Tense", "\"Tense\" IN ('present', 'imperfect', 'future', 'aorist', 'perfect', 'pluperfect')");
                    table.CheckConstraint("CK_Paradigms_Voice", "\"Voice\" IN ('active', 'middle', 'passive', 'middle-passive')");
                });

            migrationBuilder.CreateTable(
                name: "Parsings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Code = table.Column<string>(type: "text", nullable: false),
                    PartOfSpeech = table.Column<string>(type: "text", nullable: false),
                    Subtype = table.Column<string>(type: "text", nullable: true),
                    Tense = table.Column<string>(type: "text", nullable: true),
                    IsSecondForm = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    Voice = table.Column<string>(type: "text", nullable: true),
                    IsDeponent = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    Mood = table.Column<string>(type: "text", nullable: true),
                    Person = table.Column<short>(type: "smallint", nullable: true),
                    Cases = table.Column<string[]>(type: "text[]", nullable: true),
                    Number = table.Column<string>(type: "text", nullable: true),
                    Genders = table.Column<string[]>(type: "text[]", nullable: true),
                    Description = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedInVersion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Parsings", x => x.Id);
                    table.CheckConstraint("CK_Parsings_Cases", "\"Cases\" <@ ARRAY['nominative', 'genitive', 'dative', 'accusative', 'vocative']::text[]");
                    table.CheckConstraint("CK_Parsings_Genders", "\"Genders\" <@ ARRAY['masculine', 'feminine', 'neuter']::text[]");
                    table.CheckConstraint("CK_Parsings_Mood", "\"Mood\" IN ('indicative', 'subjunctive', 'optative', 'imperative', 'infinitive', 'participle')");
                    table.CheckConstraint("CK_Parsings_Number", "\"Number\" IN ('singular', 'plural')");
                    table.CheckConstraint("CK_Parsings_PartOfSpeech", "\"PartOfSpeech\" IN ('noun', 'adjective', 'article', 'pronoun', 'verb', 'adverb', 'conjunction', 'preposition', 'particle', 'interjection', 'indeclinable')");
                    table.CheckConstraint("CK_Parsings_Person", "\"Person\" BETWEEN 1 AND 3");
                    table.CheckConstraint("CK_Parsings_Subtype", "\"Subtype\" IN ('personal', 'relative', 'demonstrative', 'reflexive', 'reciprocal', 'possessive', 'interrogative', 'indefinite', 'correlative', 'person', 'location', 'title', 'gentilic', 'comparative', 'superlative', 'numeral', 'negative', 'hebrew', 'aramaic')");
                    table.CheckConstraint("CK_Parsings_Tense", "\"Tense\" IN ('present', 'imperfect', 'future', 'aorist', 'perfect', 'pluperfect')");
                    table.CheckConstraint("CK_Parsings_Voice", "\"Voice\" IN ('active', 'middle', 'passive', 'middle-passive')");
                });

            migrationBuilder.CreateTable(
                name: "WordLists",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false),
                    Purpose = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedInVersion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WordLists", x => x.Id);
                    table.CheckConstraint("CK_WordLists_Purpose", "\"Purpose\" IN ('quiz-gloss', 'reference')");
                });

            migrationBuilder.CreateTable(
                name: "Verses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BookId = table.Column<short>(type: "smallint", nullable: false),
                    Chapter = table.Column<short>(type: "smallint", nullable: false),
                    VerseNumber = table.Column<short>(type: "smallint", nullable: false),
                    Ref = table.Column<int>(type: "integer", nullable: false),
                    Text = table.Column<string>(type: "text", nullable: false),
                    TokenCount = table.Column<short>(type: "smallint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedInVersion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Verses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Verses_Books_BookId",
                        column: x => x.BookId,
                        principalTable: "Books",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "VocabularyDecks",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    Kind = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false),
                    BookId = table.Column<short>(type: "smallint", nullable: true),
                    MinFrequency = table.Column<int>(type: "integer", nullable: true),
                    MaxFrequency = table.Column<int>(type: "integer", nullable: true),
                    SortOrder = table.Column<short>(type: "smallint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedInVersion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VocabularyDecks", x => x.Id);
                    table.CheckConstraint("CK_VocabularyDecks_Kind", "\"Kind\" IN ('frequency', 'book')");
                    table.ForeignKey(
                        name: "FK_VocabularyDecks_Books_BookId",
                        column: x => x.BookId,
                        principalTable: "Books",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ContentEdits",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ContentVersion = table.Column<int>(type: "integer", nullable: false),
                    TableName = table.Column<string>(type: "text", nullable: false),
                    RowId = table.Column<string>(type: "text", nullable: false),
                    Operation = table.Column<string>(type: "text", nullable: false),
                    ColumnName = table.Column<string>(type: "text", nullable: true),
                    OldValue = table.Column<string>(type: "jsonb", nullable: true),
                    NewValue = table.Column<string>(type: "jsonb", nullable: true),
                    EditedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    EditedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Reason = table.Column<string>(type: "text", nullable: false),
                    RevertsEditId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContentEdits", x => x.Id);
                    table.CheckConstraint("CK_ContentEdits_Operation", "\"Operation\" IN ('update', 'insert', 'delete')");
                    table.ForeignKey(
                        name: "FK_ContentEdits_ContentEdits_RevertsEditId",
                        column: x => x.RevertsEditId,
                        principalTable: "ContentEdits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ContentEdits_ContentReleases_ContentVersion",
                        column: x => x.ContentVersion,
                        principalTable: "ContentReleases",
                        principalColumn: "Version",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ContentEdits_Users_EditedByUserId",
                        column: x => x.EditedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "VocabularyEntries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Headword = table.Column<string>(type: "text", nullable: false),
                    MatchKey = table.Column<string>(type: "text", nullable: false),
                    FoldKey = table.Column<string>(type: "text", nullable: false),
                    Gloss = table.Column<string>(type: "text", nullable: false),
                    Frequency = table.Column<int>(type: "integer", nullable: false),
                    LemmaId = table.Column<int>(type: "integer", nullable: true),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedInVersion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VocabularyEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VocabularyEntries_Lemmas_LemmaId",
                        column: x => x.LemmaId,
                        principalTable: "Lemmas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ParadigmCells",
                columns: table => new
                {
                    ParadigmId = table.Column<string>(type: "text", nullable: false),
                    RowKey = table.Column<string>(type: "text", nullable: false),
                    ColumnKey = table.Column<string>(type: "text", nullable: false),
                    Form = table.Column<string>(type: "text", nullable: false),
                    Segments = table.Column<string>(type: "jsonb", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedInVersion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ParadigmCells", x => new { x.ParadigmId, x.RowKey, x.ColumnKey });
                    table.ForeignKey(
                        name: "FK_ParadigmCells_Paradigms_ParadigmId",
                        column: x => x.ParadigmId,
                        principalTable: "Paradigms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WordForms",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Text = table.Column<string>(type: "text", nullable: false),
                    MatchKey = table.Column<string>(type: "text", nullable: false),
                    FoldKey = table.Column<string>(type: "text", nullable: false),
                    LemmaId = table.Column<int>(type: "integer", nullable: false),
                    ParsingId = table.Column<int>(type: "integer", nullable: false),
                    Gloss = table.Column<string>(type: "text", nullable: true),
                    Frequency = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedInVersion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WordForms", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WordForms_Lemmas_LemmaId",
                        column: x => x.LemmaId,
                        principalTable: "Lemmas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WordForms_Parsings_ParsingId",
                        column: x => x.ParsingId,
                        principalTable: "Parsings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WordListItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    WordListId = table.Column<string>(type: "text", nullable: false),
                    Text = table.Column<string>(type: "text", nullable: false),
                    MatchKey = table.Column<string>(type: "text", nullable: false),
                    Gloss = table.Column<string>(type: "text", nullable: true),
                    ParsingId = table.Column<int>(type: "integer", nullable: true),
                    Data = table.Column<string>(type: "jsonb", nullable: true),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedInVersion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WordListItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WordListItems_Parsings_ParsingId",
                        column: x => x.ParsingId,
                        principalTable: "Parsings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WordListItems_WordLists_WordListId",
                        column: x => x.WordListId,
                        principalTable: "WordLists",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "VocabularyDeckEntries",
                columns: table => new
                {
                    DeckId = table.Column<string>(type: "text", nullable: false),
                    EntryId = table.Column<int>(type: "integer", nullable: false),
                    BookFrequency = table.Column<int>(type: "integer", nullable: true),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedInVersion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VocabularyDeckEntries", x => new { x.DeckId, x.EntryId });
                    table.ForeignKey(
                        name: "FK_VocabularyDeckEntries_VocabularyDecks_DeckId",
                        column: x => x.DeckId,
                        principalTable: "VocabularyDecks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_VocabularyDeckEntries_VocabularyEntries_EntryId",
                        column: x => x.EntryId,
                        principalTable: "VocabularyEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Tokens",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    VerseId = table.Column<int>(type: "integer", nullable: false),
                    Position = table.Column<short>(type: "smallint", nullable: false),
                    Text = table.Column<string>(type: "text", nullable: false),
                    Prefix = table.Column<string>(type: "text", nullable: false, defaultValue: ""),
                    Suffix = table.Column<string>(type: "text", nullable: false, defaultValue: ""),
                    WordFormId = table.Column<int>(type: "integer", nullable: false),
                    Gloss = table.Column<string>(type: "text", nullable: true),
                    SourceMorph = table.Column<string>(type: "text", nullable: false),
                    SourceStrong = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedInVersion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Tokens_Verses_VerseId",
                        column: x => x.VerseId,
                        principalTable: "Verses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Tokens_WordForms_WordFormId",
                        column: x => x.WordFormId,
                        principalTable: "WordForms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Books_OsisCode",
                table: "Books",
                column: "OsisCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Books_UsfmCode",
                table: "Books",
                column: "UsfmCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ContentEdits_ContentVersion",
                table: "ContentEdits",
                column: "ContentVersion");

            migrationBuilder.CreateIndex(
                name: "IX_ContentEdits_EditedByUserId",
                table: "ContentEdits",
                column: "EditedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ContentEdits_RevertsEditId",
                table: "ContentEdits",
                column: "RevertsEditId");

            migrationBuilder.CreateIndex(
                name: "IX_ContentEdits_TableName_RowId_EditedAt",
                table: "ContentEdits",
                columns: new[] { "TableName", "RowId", "EditedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Lemmas_FoldKey",
                table: "Lemmas",
                column: "FoldKey");

            migrationBuilder.CreateIndex(
                name: "IX_Lemmas_Gloss_trgm",
                table: "Lemmas",
                column: "Gloss")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "IX_Lemmas_MatchKey",
                table: "Lemmas",
                column: "MatchKey");

            migrationBuilder.CreateIndex(
                name: "IX_Lemmas_StrongNumber",
                table: "Lemmas",
                column: "StrongNumber");

            migrationBuilder.CreateIndex(
                name: "IX_Lemmas_Text_StrongNumber_StrongSuffix",
                table: "Lemmas",
                columns: new[] { "Text", "StrongNumber", "StrongSuffix" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Parsings_Cases",
                table: "Parsings",
                column: "Cases")
                .Annotation("Npgsql:IndexMethod", "gin");

            migrationBuilder.CreateIndex(
                name: "IX_Parsings_Code",
                table: "Parsings",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Parsings_Genders",
                table: "Parsings",
                column: "Genders")
                .Annotation("Npgsql:IndexMethod", "gin");

            migrationBuilder.CreateIndex(
                name: "IX_Parsings_PartOfSpeech_Tense_Voice_Mood",
                table: "Parsings",
                columns: new[] { "PartOfSpeech", "Tense", "Voice", "Mood" });

            migrationBuilder.CreateIndex(
                name: "IX_Tokens_VerseId_Position",
                table: "Tokens",
                columns: new[] { "VerseId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tokens_WordFormId",
                table: "Tokens",
                column: "WordFormId");

            migrationBuilder.CreateIndex(
                name: "IX_Verses_BookId_Chapter_VerseNumber",
                table: "Verses",
                columns: new[] { "BookId", "Chapter", "VerseNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Verses_Ref",
                table: "Verses",
                column: "Ref",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VocabularyDeckEntries_EntryId",
                table: "VocabularyDeckEntries",
                column: "EntryId");

            migrationBuilder.CreateIndex(
                name: "IX_VocabularyDecks_BookId",
                table: "VocabularyDecks",
                column: "BookId");

            migrationBuilder.CreateIndex(
                name: "IX_VocabularyEntries_FoldKey",
                table: "VocabularyEntries",
                column: "FoldKey");

            migrationBuilder.CreateIndex(
                name: "IX_VocabularyEntries_Headword",
                table: "VocabularyEntries",
                column: "Headword",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VocabularyEntries_LemmaId",
                table: "VocabularyEntries",
                column: "LemmaId");

            migrationBuilder.CreateIndex(
                name: "IX_VocabularyEntries_MatchKey",
                table: "VocabularyEntries",
                column: "MatchKey");

            migrationBuilder.CreateIndex(
                name: "IX_WordForms_FoldKey",
                table: "WordForms",
                column: "FoldKey");

            migrationBuilder.CreateIndex(
                name: "IX_WordForms_LemmaId",
                table: "WordForms",
                column: "LemmaId");

            migrationBuilder.CreateIndex(
                name: "IX_WordForms_MatchKey_LemmaId_ParsingId",
                table: "WordForms",
                columns: new[] { "MatchKey", "LemmaId", "ParsingId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WordForms_ParsingId",
                table: "WordForms",
                column: "ParsingId");

            migrationBuilder.CreateIndex(
                name: "IX_WordListItems_ParsingId",
                table: "WordListItems",
                column: "ParsingId");

            migrationBuilder.CreateIndex(
                name: "IX_WordListItems_WordListId_MatchKey",
                table: "WordListItems",
                columns: new[] { "WordListId", "MatchKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ContentAreas");

            migrationBuilder.DropTable(
                name: "ContentEdits");

            migrationBuilder.DropTable(
                name: "ParadigmCells");

            migrationBuilder.DropTable(
                name: "Tokens");

            migrationBuilder.DropTable(
                name: "VocabularyDeckEntries");

            migrationBuilder.DropTable(
                name: "WordListItems");

            migrationBuilder.DropTable(
                name: "ContentReleases");

            migrationBuilder.DropTable(
                name: "Paradigms");

            migrationBuilder.DropTable(
                name: "Verses");

            migrationBuilder.DropTable(
                name: "WordForms");

            migrationBuilder.DropTable(
                name: "VocabularyDecks");

            migrationBuilder.DropTable(
                name: "VocabularyEntries");

            migrationBuilder.DropTable(
                name: "WordLists");

            migrationBuilder.DropTable(
                name: "Parsings");

            migrationBuilder.DropTable(
                name: "Books");

            migrationBuilder.DropTable(
                name: "Lemmas");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,");
        }
    }
}
