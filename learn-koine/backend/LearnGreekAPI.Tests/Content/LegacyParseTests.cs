using LearnGreekAPI.Content.Legacy;
using LearnGreekAPI.Models.Data.Content;

namespace LearnGreekAPI.Tests.Content;

/// <summary>Plan items C2 and C3.2: the description grammar of content-api.md 5.2, one case per row, and the article strings of 5.5.</summary>
public class LegacyParseTests
{
    private static Parsing P(string pos, string? subtype = null, string? tense = null, bool second = false, string? voice = null,
        bool deponent = false, string? mood = null, short? person = null, string[]? cases = null, string? number = null, string[]? genders = null)
        => new()
        {
            PartOfSpeech = pos, Subtype = subtype, Tense = tense, IsSecondForm = second, Voice = voice, IsDeponent = deponent,
            Mood = mood, Person = person, Cases = cases, Number = number, Genders = genders,
        };

    public static TheoryData<Parsing, string> Rows => new()
    {
        { P("noun", cases: ["genitive"], number: "singular", genders: ["masculine"], subtype: "person"), "Noun, genitive, singular, masculine, Person" },
        { P("noun", cases: ["vocative"], number: "singular", genders: ["masculine"]), "Noun, Vocative, singular, masculine" },
        { P("noun", cases: ["nominative", "vocative"], number: "plural", genders: ["feminine"], subtype: "location"), "Noun, Vocative or nominative, plural, feminine, Location" },
        { P("noun", cases: ["dative"], number: "plural", genders: ["masculine"], subtype: "title"), "Noun, dative, plural, masculine, Title" },
        { P("noun", cases: ["dative"], number: "plural", genders: ["masculine"], subtype: "gentilic"), "Noun, dative, plural, masculine, Gentilic" },
        { P("adjective", cases: ["accusative"], number: "singular", genders: ["neuter"], subtype: "comparative"), "Adjective, accusative, singular, neuter, Comparative" },
        { P("adjective", cases: ["nominative"], number: "plural", genders: ["neuter"], subtype: "superlative"), "Adjective, nominative, plural, neuter, Superlative" },
        { P("adjective", subtype: "numeral"), "Adjective, Numeral" },
        { P("article", cases: ["accusative", "nominative"], number: "singular", genders: ["neuter"]), "definite article, nominative or accusative, singular, neuter" },
        { P("pronoun", "personal", person: 1, cases: ["genitive"], number: "plural"), "Personal pronoun, first, genitive, plural" },
        { P("pronoun", "personal", cases: ["genitive"], number: "singular", genders: ["masculine"]), "Personal pronoun, genitive, singular, masculine" },
        { P("pronoun", "relative", cases: ["nominative"], number: "plural", genders: ["feminine"]), "Relative pronoun, nominative, plural, feminine" },
        { P("pronoun", "demonstrative", cases: ["accusative"], number: "plural", genders: ["neuter"]), "Demonstrative pronoun, accusative, plural, neuter" },
        { P("pronoun", "reflexive", person: 3, cases: ["accusative"], number: "singular", genders: ["feminine"]), "Reflexive pronoun, third, accusative, singular, feminine" },
        { P("pronoun", "reciprocal", cases: ["dative"], number: "plural", genders: ["masculine"]), "Reciprocal pronoun, dative, plural, masculine" },
        { P("pronoun", "possessive", person: 1, cases: ["accusative"], number: "singular", genders: ["feminine"]), "Possessive pronoun, first, accusative, singular, feminine" },
        { P("pronoun", "interrogative", cases: ["accusative"], number: "singular", genders: ["feminine"]), "Interrogative pronoun, accusative, singular, feminine" },
        { P("pronoun", "indefinite", cases: ["nominative"], number: "singular", genders: ["neuter"]), "Indefinite pronoun, nominative, singular, neuter" },
        { P("pronoun", "correlative", cases: ["accusative"], number: "plural", genders: ["neuter"]), "Correlative pronoun, accusative, plural, neuter" },
        { P("verb", tense: "aorist", second: true, voice: "active", mood: "indicative", person: 3, number: "singular"), "Verb, 2nd aorist, active, indicative, third, singular" },
        { P("verb", tense: "present", voice: "middle-passive", deponent: true, mood: "participle", cases: ["nominative"], number: "plural", genders: ["masculine"]), "Verb, present, Middle or Passive deponent, Participle, nominative, plural, masculine" },
        { P("verb", tense: "aorist", voice: "passive", deponent: true, mood: "indicative", person: 3, number: "plural"), "Verb, aorist, Passive deponent, indicative, third, plural" },
        { P("verb", tense: "future", voice: "middle", deponent: true, mood: "indicative", person: 1, number: "singular"), "Verb, future, Middle deponent, indicative, first, singular" },
        { P("verb", tense: "present", voice: "middle-passive", mood: "subjunctive", person: 2, number: "plural"), "Verb, present, middle or passive, subjunctive, second, plural" },
        { P("verb", tense: "perfect", voice: "passive", mood: "infinitive"), "Verb, perfect, passive, Infinitive" },
        { P("verb", tense: "pluperfect", voice: "active", mood: "optative", person: 3, number: "singular"), "Verb, pluperfect, active, optative, third, singular" },
        { P("verb", tense: "imperfect", voice: "middle", mood: "imperative", person: 2, number: "singular"), "Verb, imperfect, middle, imperative, second, singular" },
        { P("adverb"), "Adverb" },
        { P("conjunction"), "Conjunction" },
        { P("preposition"), "Preposition" },
        { P("interjection"), "Interjection" },
        { P("particle"), "Particle" },
        { P("particle", "negative"), "Particle, Negative" },
        { P("particle", "interrogative"), "Particle, Interrogative" },
        { P("indeclinable", "hebrew"), "Hebrew transliterated word (indeclinable)" },
        { P("indeclinable", "aramaic"), "Aramaic transliterated word (indeclinable)" },
    };

    [Theory]
    [MemberData(nameof(Rows))]
    public void Describes(Parsing parsing, string expected) => Assert.Equal(expected, LegacyParse.Describe(parsing));

    [Fact]
    public void ForWordJoinsCodeAndDescriptionWithTheFullWidthBar()
    {
        var p = P("noun", cases: ["vocative"], number: "singular", genders: ["masculine"]);
        p.Code = "N-VSM";
        Assert.Equal("N-VSM｜Noun, Vocative, singular, masculine", LegacyParse.ForWord(p));
    }

    [Fact]
    public void ActiveDeponentIsRejected()
        => Assert.Throws<ArgumentException>(() => LegacyParse.Describe(P("verb", tense: "present", voice: "active", deponent: true, mood: "indicative", person: 1, number: "singular")));

    [Fact]
    public void ArticleStringIsWrittenAsTheFrontendDoes()
    {
        // jsonb returns keys ordered by length and with spaces; the output must match JSON.stringify.
        const string jsonb = "{\"case\": [\"nominative\", \"accusative\"], \"gender\": [\"neuter\"], \"number\": \"singular\"}";
        Assert.Equal("{\"case\":[\"nominative\",\"accusative\"],\"number\":\"singular\",\"gender\":[\"neuter\"]} definite article",
            LegacyParse.ForArticle(jsonb));
    }

    [Theory]
    [MemberData(nameof(Rows))]
    public void EveryRowSatisfiesTheFrontendChecks(Parsing parsing, string expected)
    {
        parsing.Code = "X";
        var article = parsing.PartOfSpeech == "article" ? LenientArticle.FromParsing(parsing) : null;
        var parse = LegacyParse.ForWord(parsing, article);
        Assert.Empty(CompatibilityChecks.Check(parse, parsing, article, expected));
    }

    [Fact]
    public void ScoresMatchTheTableOf54()
    {
        Assert.Equal(10, CompatibilityChecks.Score("V-PAP-NSM｜Verb, present, active, Participle, nominative, singular, masculine"));
        Assert.Equal(7, CompatibilityChecks.Score("V-PAN｜Verb, present, active, Infinitive"));
        Assert.Equal(0, CompatibilityChecks.Score("S-1SNSF｜Possessive pronoun, first, nominative, singular, feminine"));
        Assert.Equal(3, CompatibilityChecks.Score("{\"case\":[\"genitive\"],\"number\":\"singular\",\"gender\":[\"feminine\"]} definite article"));
    }

    [Fact]
    public void ArticleNumberMayBeAnArrayAndOrderIsKept()
    {
        const string jsonb = "{\"case\": [\"genitive\"], \"gender\": [\"masculine\", \"feminine\", \"neuter\"], \"number\": [\"plural\"]}";
        Assert.Equal("{\"case\":[\"genitive\"],\"number\":[\"plural\"],\"gender\":[\"masculine\",\"feminine\",\"neuter\"]} definite article",
            LegacyParse.ForArticle(jsonb));
    }

    [Fact]
    public void LenientArticleFromListDataIsCanonicalAndKeepsTheFrontendString()
    {
        const string jsonb = "{\"case\": [\"accusative\", \"nominative\"], \"gender\": [\"neuter\"], \"number\": \"singular\"}";
        var article = LenientArticle.FromListData(jsonb);
        Assert.Equal(["nominative", "accusative"], article.Cases);
        Assert.Equal(["singular"], article.Numbers);
        Assert.Equal(["neuter"], article.Genders);
        Assert.True(article.FromList);
        Assert.Equal("{\"case\":[\"accusative\",\"nominative\"],\"number\":\"singular\",\"gender\":[\"neuter\"]} definite article", article.LegacyParse);
    }

    [Fact]
    public void ArticleWithNoListItemIsGradedOnItsOwnParsing()
    {
        var p = P("article", cases: ["nominative"], number: "singular", genders: ["feminine"]);
        p.Code = "T-NSF";
        var article = LenientArticle.FromParsing(p);
        Assert.False(article.FromList);
        Assert.Equal("T-NSF｜definite article, nominative, singular, feminine", article.LegacyParse);
        Assert.Equal(article.LegacyParse, LegacyParse.ForWord(p, null));

        var vocative = P("article", cases: ["vocative"], number: "singular", genders: ["masculine"]);
        vocative.Code = "T-VSM";
        var fallback = LenientArticle.FromParsing(vocative);
        Assert.Equal("T-VSM｜definite article, Vocative, singular, masculine", fallback.LegacyParse);
        Assert.Empty(CompatibilityChecks.Check(fallback.LegacyParse, vocative, fallback, LegacyParse.Describe(vocative)));
        Assert.Equal(["singular"], article.Numbers);
    }

    [Fact]
    public void ForWordUsesTheListItemForArticlesOnly()
    {
        var article = LenientArticle.FromListData("{\"case\": [\"nominative\", \"accusative\"], \"gender\": [\"neuter\"], \"number\": \"singular\"}");
        var t = P("article", cases: ["nominative"], number: "singular", genders: ["neuter"]);
        t.Code = "T-NSN";
        Assert.Equal("{\"case\":[\"nominative\",\"accusative\"],\"number\":\"singular\",\"gender\":[\"neuter\"]} definite article", LegacyParse.ForWord(t, article));

        var n = P("noun", cases: ["genitive"], number: "singular", genders: ["masculine"], subtype: "person");
        n.Code = "N-GSM-P";
        Assert.Equal("N-GSM-P｜Noun, genitive, singular, masculine, Person", LegacyParse.ForWord(n, article));
    }

    [Fact]
    public void VocativeOrNominativeIsLenientOnNominativeAndShowsNoVocativeMarker()
    {
        // Legacy lexicon "V" case letters are seeded as vocative + nominative (N-VNSM). The grids then accept
        // nominative (A3) and do not show the vocative-only marker (A1); see content-api.md "C3.2 as built".
        var p = P("noun", cases: ["vocative", "nominative"], number: "singular", genders: ["masculine"]);
        p.Code = "N-VNSM";
        var parse = LegacyParse.ForWord(p, null);
        Assert.Equal("N-VNSM｜Noun, Vocative or nominative, singular, masculine", parse);
        Assert.Empty(CompatibilityChecks.Check(parse, p, null, LegacyParse.Describe(p)));
        Assert.Contains("nominative", parse);
        Assert.False(parse.Contains("Vocative") && !parse.Contains("nominative"));
    }
}
