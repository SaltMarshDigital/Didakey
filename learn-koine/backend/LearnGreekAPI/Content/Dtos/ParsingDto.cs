using System.Globalization;
using LearnGreekAPI.Models.Data.Content;

namespace LearnGreekAPI.Content.Dtos;

/// <summary>
/// The <c>Parsing</c> shape of content-api.md 4.3: every value lower case, from <see cref="ContentVocabulary"/>.
/// <c>cases</c> and <c>genders</c> are in canonical order (<see cref="ContentVocabulary.Cases"/>,
/// <see cref="ContentVocabulary.Genders"/>), whatever order the row stores them in.
/// </summary>
public sealed record ParsingDto(
    string Code,
    string PartOfSpeech,
    string? Subtype,
    string? Tense,
    bool IsSecondForm,
    string? Voice,
    bool IsDeponent,
    string? Mood,
    int? Person,
    IReadOnlyList<string>? Cases,
    string? Number,
    IReadOnlyList<string>? Genders,
    string Description)
{
    public static ParsingDto From(Parsing p) => new(
        p.Code,
        p.PartOfSpeech,
        p.Subtype,
        p.Tense,
        p.IsSecondForm,
        p.Voice,
        p.IsDeponent,
        p.Mood,
        p.Person,
        Canonical(p.Cases, ContentVocabulary.Cases),
        p.Number,
        Canonical(p.Genders, ContentVocabulary.Genders),
        p.Description);

    /// <summary>The values in the order of <paramref name="order"/>; values not in it keep their place at the end.</summary>
    public static IReadOnlyList<string>? Canonical(IReadOnlyList<string>? values, string[] order)
        => values?.OrderBy(v => Array.IndexOf(order, v) is var i and >= 0 ? i : int.MaxValue).ToArray();
}

/// <summary>The <c>LemmaRef</c> shape of content-api.md 4.3.</summary>
/// <param name="Strong"><c>G2424</c>, or <c>G4139.5</c> when the lemma has a fifth Strong's digit.</param>
public sealed record LemmaRefDto(int Id, string Text, string Strong, string Gloss)
{
    public static LemmaRefDto From(Lemma lemma) => new(lemma.Id, lemma.Text, StrongOf(lemma), lemma.Gloss);

    public static string StrongOf(Lemma lemma)
        => "G" + lemma.StrongNumber.ToString(CultureInfo.InvariantCulture)
           + (lemma.StrongSuffix != 0 ? "." + lemma.StrongSuffix.ToString(CultureInfo.InvariantCulture) : string.Empty);
}
