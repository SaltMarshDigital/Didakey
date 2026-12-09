using Microsoft.EntityFrameworkCore;
using LearnGreekAPI.Content;
using LearnGreekAPI.Models.Data;
using LearnGreekAPI.Models.Data.Content;

namespace LearnGreekAPI.Models
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        /// <summary>Name of the unique index on <c>Users.NormalizedUsername</c>.</summary>
        public const string UsernameUniqueIndex = "IX_Users_NormalizedUsername";

        required public DbSet<User> Users { get; set; }
        required public DbSet<VerseScore> VerseScores { get; set; }

        // Content tables (plan item C2; configured in ContentModel).
        public DbSet<Book> Books => Set<Book>();
        public DbSet<Verse> Verses => Set<Verse>();
        public DbSet<Lemma> Lemmas => Set<Lemma>();
        public DbSet<Parsing> Parsings => Set<Parsing>();
        public DbSet<WordForm> WordForms => Set<WordForm>();
        public DbSet<Token> Tokens => Set<Token>();
        public DbSet<VocabularyEntry> VocabularyEntries => Set<VocabularyEntry>();
        public DbSet<VocabularyDeck> VocabularyDecks => Set<VocabularyDeck>();
        public DbSet<VocabularyDeckEntry> VocabularyDeckEntries => Set<VocabularyDeckEntry>();
        public DbSet<WordList> WordLists => Set<WordList>();
        public DbSet<WordListItem> WordListItems => Set<WordListItem>();
        public DbSet<Paradigm> Paradigms => Set<Paradigm>();
        public DbSet<ParadigmCell> ParadigmCells => Set<ParadigmCell>();
        public DbSet<ContentRelease> ContentReleases => Set<ContentRelease>();
        public DbSet<ContentArea> ContentAreas => Set<ContentArea>();
        public DbSet<ContentEdit> ContentEdits => Set<ContentEdit>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<User>()
                .HasIndex(u => u.NormalizedUsername)
                .IsUnique()
                .HasDatabaseName(UsernameUniqueIndex);

            modelBuilder.Entity<VerseScore>()
                .HasOne(vs => vs.User)
                .WithMany()
                .HasForeignKey(vs => vs.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<VerseScore>()
                .HasIndex(vs => new { vs.UserId, vs.VerseReference })
                .IsUnique();

            ContentModel.Configure(modelBuilder);
        }
    }
}
