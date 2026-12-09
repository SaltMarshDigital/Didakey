using System.Text.Json;
using LearnGreekAPI.Content.Seed;

namespace LearnGreekAPI.Tests.Content;

/// <summary>Plan item C2: SR x-morph decoding and the Robinson-style codes of the lexicon.</summary>
public class MorphologyTests
{
    [Fact]
    public void DecodesFiniteVerb()
    {
        var m = SrMorph.Parse("Gr,V,IAA3..S");
        Assert.Equal(('V', "indicative", "aorist", "active", (short?)3, (string?)null, (string?)null, "singular"),
            (m.PartOfSpeech, m.Mood, m.Tense, m.Voice, m.Person, m.Case, m.Gender, m.Number));
        Assert.True(m.HasVerbInflection);
    }

    [Fact]
    public void DecodesParticipleAndPerfect()
    {
        var m = SrMorph.Parse("Gr,V,PEA.NMP");
        Assert.Equal(("participle", "perfect", "active", "nominative", "masculine", "plural"),
            (m.Mood, m.Tense, m.Voice, m.Case, m.Gender, m.Number));
        Assert.Null(m.Person);
    }

    [Fact]
    public void DecodesPronounWithoutGender()
    {
        var m = SrMorph.Parse("Gr,R,...1G.S");
        Assert.Equal(((short?)1, "genitive", (string?)null, "singular"), (m.Person, m.Case, m.Gender, m.Number));
        Assert.False(m.HasVerbInflection);
    }

    [Theory]
    [InlineData("Gr,N,....NMS")]
    [InlineData("Gr,C,.......")]
    [InlineData("Gr,I,MAA2..S")]
    [InlineData("Gr,E,....VFS")]
    public void AcceptsCodesThatOccur(string code) => Assert.NotNull(SrMorph.TryParse(code));

    [Theory]
    [InlineData("Gr,N,....NMS.")]
    [InlineData("Gr,X,.......")]
    [InlineData("Gr,V,IAA4..S")]
    [InlineData("Gr,V,IAX3..S")]
    [InlineData("He,N,....NMS")]
    public void RejectsUnknownCodes(string code) => Assert.Null(SrMorph.TryParse(code));

    [Theory]
    [InlineData("V-2AAI-3S")]
    [InlineData("V-PNP-NPM")]
    [InlineData("V-AOI-3P")]
    [InlineData("V-RPP-ASF")]
    [InlineData("V-PAN")]
    [InlineData("N-GSM-P")]
    [InlineData("N-NSF-L")]
    [InlineData("A-ASN-C")]
    [InlineData("T-NSM")]
    [InlineData("P-1GS")]
    [InlineData("P-GSM")]
    [InlineData("F-3ASF")]
    [InlineData("S-1PASF")]
    [InlineData("R-NPF")]
    [InlineData("X-NSN")]
    [InlineData("ADV")]
    [InlineData("CONJ")]
    [InlineData("PREP")]
    [InlineData("PRT-N")]
    [InlineData("INJ")]
    [InlineData("HEB")]
    [InlineData("ARAM")]
    public void LexiconCodesRoundTrip(string code) => Assert.Equal(code, RobinsonCode.Decode(code).Code);

    [Fact]
    public void LegacyVocativeMeansVocativeOrNominative()
    {
        var spec = RobinsonCode.Decode("N-VSM-P");
        Assert.Equal(["vocative", "nominative"], spec.Cases!);
        Assert.Equal("N-VNSM-P", spec.Code);
        Assert.Equal("Noun, Vocative or nominative, singular, masculine, Person", spec.Describe());
    }

    [Theory]
    [InlineData("P-1NS-K", "P-1NS")]          // crasis with καί: no column
    [InlineData("ADV-I", "ADV")]
    [InlineData("CONJ-N", "CONJ")]
    [InlineData("HEB-T", "HEB")]
    [InlineData("A-NSM-PG", "A-NSM-LG")]       // person and location gentilics share one subtype
    [InlineData("Q-APN", "I-APN")]             // correlative or interrogative → interrogative
    [InlineData("A-NUI", "A-NUI")]             // indeclinable numeral, no inflection
    public void LossyCodesAreReEncodedFromColumns(string legacy, string stored)
        => Assert.Equal(stored, RobinsonCode.Decode(legacy).Code);

    [Fact]
    public void PossessiveKeepsPossessorNumberOnlyInTheCode()
    {
        var spec = RobinsonCode.Decode("S-1PASF");
        Assert.Equal(("possessive", (short?)1, "plural", "singular"), (spec.Subtype, spec.Person, spec.PossessorNumber, spec.Number));
        Assert.Equal("Possessive pronoun, first, accusative, singular, feminine", spec.Describe());
    }

    [Theory]
    [InlineData("Z-NSM")]
    [InlineData("N-NSM-Q")]
    [InlineData("V-2XAI-3S")]
    [InlineData("N-XSM")]
    public void RejectsUnknownCodes2(string code) => Assert.Throws<FormatException>(() => RobinsonCode.Decode(code));

    [Fact]
    public void EveryLexiconCodeDecodes()
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(RepoPaths.Root, "content-seed", "word-usages.json")));
        var failures = doc.RootElement.GetProperty("entries").EnumerateArray()
            .Select(e => e.GetProperty("code").GetString()!)
            .Distinct()
            .Where(code =>
            {
                try
                {
                    _ = RobinsonCode.Decode(code).Code;
                    return false;
                }
                catch (FormatException)
                {
                    return true;
                }
            })
            .ToList();
        Assert.Empty(failures);
    }
}
