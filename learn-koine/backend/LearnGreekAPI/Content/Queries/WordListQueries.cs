using System.Text.Json;
using LearnGreekAPI.Content.Dtos;
using LearnGreekAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace LearnGreekAPI.Content.Queries;

/// <summary>The grammar word lists (content-api.md 4.6, 4.7 and section 8). Projections only, nothing tracked.</summary>
public sealed class WordListQueries(AppDbContext db)
{
    /// <summary>The fixed list order of 4.6 (the table has no sort column). Lists not named here follow, by id.</summary>
    private static readonly string[] ListOrder =
        ["articles", "pronouns", "prepositions", "conjunctions", "adverbs", "interjections"];

    /// <summary>Every list with its item count: one SQL command (lists with a correlated <c>count(*)</c>).</summary>
    public async Task<IReadOnlyList<WordListDto>> ListAsync(CancellationToken ct)
    {
        var lists = await db.WordLists.AsNoTracking()
            .Select(l => new WordListDto(l.Id, l.Name, l.Description, l.Purpose, l.Items.Count()))
            .ToListAsync(ct);

        return lists.OrderBy(l => OrderOf(l.Id)).ThenBy(l => l.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// One list and all its items in <c>SortOrder</c>, or <c>null</c> when there is no such list: two SQL commands
    /// (the list row; the items left-joined to their parsings), one when the list does not exist.
    /// </summary>
    public async Task<WordListResponse?> GetAsync(string id, int contentVersion, CancellationToken ct)
    {
        var list = await db.WordLists.AsNoTracking()
            .Where(l => l.Id == id)
            .Select(l => new { l.Id, l.Name, l.Description, l.Purpose })
            .SingleOrDefaultAsync(ct);
        if (list is null)
        {
            return null;
        }

        var rows = await db.WordListItems.AsNoTracking()
            .Where(i => i.WordListId == id)
            .OrderBy(i => i.SortOrder)
            .ThenBy(i => i.Id)
            .Select(i => new
            {
                i.Id,
                i.Text,
                i.MatchKey,
                i.Gloss,
                i.Data,
                Parsing = i.Parsing == null
                    ? null
                    : new ParsingDto(
                        i.Parsing.Code,
                        i.Parsing.PartOfSpeech,
                        i.Parsing.Subtype,
                        i.Parsing.Tense,
                        i.Parsing.IsSecondForm,
                        i.Parsing.Voice,
                        i.Parsing.IsDeponent,
                        i.Parsing.Mood,
                        (int?)i.Parsing.Person,
                        i.Parsing.Cases,
                        i.Parsing.Number,
                        i.Parsing.Genders,
                        i.Parsing.Description),
            })
            .ToListAsync(ct);

        var items = rows
            .Select(r => new WordListItemDto(r.Id, r.Text, r.MatchKey, r.Gloss, Canonical(r.Parsing), ParseData(r.Data)))
            .ToList();

        return new WordListResponse(
            contentVersion,
            new WordListDto(list.Id, list.Name, list.Description, list.Purpose, items.Count),
            items);
    }

    private static int OrderOf(string id)
    {
        var index = Array.IndexOf(ListOrder, id);
        return index < 0 ? int.MaxValue : index;
    }

    /// <summary><c>jsonb</c> text → a JSON value written as-is (an object for articles), never a JSON string.</summary>
    private static JsonElement? ParseData(string? data)
    {
        if (data is null)
        {
            return null;
        }

        using var document = JsonDocument.Parse(data);
        return document.RootElement.Clone();
    }

    /// <summary>Cases and genders in canonical order, as every parsing in the API (content-api.md, C3.2 as built, point 3).</summary>
    private static ParsingDto? Canonical(ParsingDto? p)
        => p is null ? null : p with
        {
            Cases = ParsingDto.Canonical(p.Cases, ContentVocabulary.Cases),
            Genders = ParsingDto.Canonical(p.Genders, ContentVocabulary.Genders),
        };
}
