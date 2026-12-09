using System.Globalization;
using LearnGreekAPI.Content.Api;
using LearnGreekAPI.Content.Dtos;
using LearnGreekAPI.Models;
using LearnGreekAPI.Models.Data.Content;
using Microsoft.EntityFrameworkCore;

namespace LearnGreekAPI.Content.Queries;

/// <summary>
/// Verses with their words (content-api.md 4.4, 8). A verse with words is three SQL commands: the verse row, its
/// tokens with form, lemma and parsing in one statement, and the word-list items of its articles, prepositions and
/// conjunctions (skipped when it has none). <c>include=text</c> is one command. Nothing is tracked.
/// </summary>
public sealed class VerseQueries(AppDbContext db)
{
    /// <summary>Loads a verse the snapshot already knows exists. Previous and next come from the snapshot.</summary>
    public async Task<VerseDto> GetAsync(VerseIndexEntry entry, bool withWords, ContentSnapshot snapshot, CancellationToken ct)
    {
        // 1. The verse row (unique index on Ref).
        var head = await db.Verses.AsNoTracking()
            .Where(v => v.Ref == entry.Ref)
            .Select(v => new { v.Id, v.Text })
            .SingleAsync(ct);

        IReadOnlyList<WordDto>? words = null;
        if (withWords)
        {
            // 2. Every word with form, lemma and parsing: one statement, three joins, (VerseId, Position) index.
            var rows = await ProjectWords(db.Tokens.Where(t => t.VerseId == head.Id).OrderBy(t => t.Position))
                .ToListAsync(ct);

            // 3. Article, preposition and conjunction list items for this verse's keys.
            var lists = await WordListLookup.LoadAsync(db, rows, ct);
            words = rows.Select(r => WordMapper.ToDto(r, lists)).ToList();
        }

        return ToDto(entry, head.Text, snapshot, words);
    }

    /// <summary>
    /// The token projection shared by the verse endpoints and the contract test: only the columns the API uses,
    /// never <c>SourceMorph</c>, <c>SourceStrong</c> or timestamps.
    /// </summary>
    public static IQueryable<WordRow> ProjectWords(IQueryable<Token> tokens)
        => tokens.AsNoTracking().Select(t => new WordRow(
            t.Position,
            t.Text,
            t.Prefix,
            t.Suffix,
            t.Gloss,
            t.WordFormId,
            t.WordForm.MatchKey,
            t.WordForm.Gloss,
            new Lemma
            {
                Id = t.WordForm.Lemma.Id,
                Text = t.WordForm.Lemma.Text,
                StrongNumber = t.WordForm.Lemma.StrongNumber,
                StrongSuffix = t.WordForm.Lemma.StrongSuffix,
                Gloss = t.WordForm.Lemma.Gloss,
            },
            new Parsing
            {
                Id = t.WordForm.Parsing.Id,
                Code = t.WordForm.Parsing.Code,
                PartOfSpeech = t.WordForm.Parsing.PartOfSpeech,
                Subtype = t.WordForm.Parsing.Subtype,
                Tense = t.WordForm.Parsing.Tense,
                IsSecondForm = t.WordForm.Parsing.IsSecondForm,
                Voice = t.WordForm.Parsing.Voice,
                IsDeponent = t.WordForm.Parsing.IsDeponent,
                Mood = t.WordForm.Parsing.Mood,
                Person = t.WordForm.Parsing.Person,
                Cases = t.WordForm.Parsing.Cases,
                Number = t.WordForm.Parsing.Number,
                Genders = t.WordForm.Parsing.Genders,
                Description = t.WordForm.Parsing.Description,
            }));

    /// <summary>The verse envelope from the snapshot: canonical and OSIS references, book, previous and next.</summary>
    public static VerseDto ToDto(VerseIndexEntry entry, string text, ContentSnapshot snapshot, IReadOnlyList<WordDto>? words)
    {
        if (!snapshot.Books.TryGet(entry.BookId, out var book))
        {
            throw new InvalidOperationException($"Verse {entry.Ref} names book {entry.BookId}, which the snapshot does not have.");
        }

        var index = snapshot.Verses.IndexOf(entry.Ref);
        var previous = index > 0 ? snapshot.Verses[index - 1].CanonicalRef : null;
        var next = index >= 0 && index < snapshot.Verses.Count - 1 ? snapshot.Verses[index + 1].CanonicalRef : null;

        return new VerseDto(
            entry.CanonicalRef,
            string.Create(CultureInfo.InvariantCulture, $"{book.OsisCode}.{entry.Chapter}.{entry.VerseNumber}"),
            new VerseBookDto(book.Id, book.OsisCode, book.Name, book.GreekShortTitle),
            entry.Chapter,
            entry.VerseNumber,
            text,
            previous,
            next,
            words);
    }
}
