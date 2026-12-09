using LearnGreekAPI.Content;
using LearnGreekAPI.Content.Seed;

namespace LearnGreekAPI.Tests.Content;

/// <summary>Plan item C2: the per-word rules of content-schema.md section 6.3, on real 2 John words.</summary>
public class WordAnalyzerTests
{
    private static readonly UsfmBook SecondJohn = UsfmReader.ReadFile(RepoPaths.Usfm("64-2JN.usfm"));

    private static UsfmWord Word(int verse, string text)
        => SecondJohn.Verses.Single(v => v.Number == verse).Words.First(w => w.Text == text);

    private static int _index;

    private static LexiconEntry Entry(string form, string code, int? strong, string? gloss = "gloss")
        => new(++_index, GreekText.Normalize(form), GreekText.MatchKey(form), code, RobinsonCode.Decode(code), strong, gloss);

    private static Analysis Analyze(UsfmWord word, params LexiconEntry[] lexicon)
    {
        var analyzer = new WordAnalyzer(lexicon);
        var morph = SrMorph.Parse(word.Morph);
        return analyzer.Analyze(word, morph, out var reason)
            ?? WordAnalyzer.Fallback(word, morph, reason!, lemmaVote: null);
    }

    [Fact]
    public void InflectionComesFromTheUsfmEvenWhenTheLexiconSaysOtherwise()
    {
        // 2 John 3: ˚Ἰησοῦ is genitive here; the lexicon's single entry for the spelling is a vocative.
        var a = Analyze(Word(3, "Ἰησοῦ"), Entry("Ἰησοῦ", "N-VSM-P", 2424));
        Assert.Equal(AnalysisOutcome.StrongMatch, a.Outcome);
        Assert.Equal("N-GSM-P", a.Spec.Code);
        Assert.Equal("Noun, genitive, singular, masculine, Person", a.Spec.Describe());
    }

    [Fact]
    public void LexiconClassifiesTheArticleTaggedAsPronoun()
    {
        // 2 John 1 "πάντες οἱ ἐγνωκότες": SR tags οἱ as R (pronoun); the lexicon says article.
        var word = Word(1, "οἱ");
        Assert.Equal('R', SrMorph.Parse(word.Morph).PartOfSpeech);
        var a = Analyze(word, Entry("οἱ", "T-NPM", 3588));
        Assert.Equal("T-NPM", a.Spec.Code);
    }

    [Fact]
    public void CompatiblePartOfSpeechIsUsedWhenStrongNumbersDiffer()
    {
        // The lexicon numbers by STEPBible: a different number, but a compatible part of speech.
        var a = Analyze(Word(1, "ἀγαπῶ"), Entry("ἀγαπῶ", "V-PAI-1S", 9999));
        Assert.Equal(AnalysisOutcome.CompatibleMatch, a.Outcome);
        Assert.Equal("V-PAI-1S", a.Spec.Code);
    }

    [Fact]
    public void StrongMatchIsPreferredOverAnEarlierCompatibleEntry()
    {
        var a = Analyze(Word(1, "ἀλήθειαν"),
            Entry("Ἀλήθειαν", "N-ASF-T", 1),
            Entry("ἀλήθειαν", "N-ASF", 225));
        Assert.Equal("N-ASF", a.Spec.Code);
        Assert.Equal(AnalysisOutcome.StrongMatch, a.Outcome);
    }

    [Fact]
    public void ThirdPersonPersonalPronounHasNoPersonButKeepsGender()
    {
        // αὐτῆς is Gr,R,...3GFS; Robinson writes αὐτός as P-GSF.
        var a = Analyze(Word(1, "αὐτῆς"), Entry("αὐτῆς", "P-GSF", 846));
        Assert.Equal("P-GSF", a.Spec.Code);
        Assert.Null(a.Spec.Person);
    }

    [Fact]
    public void FirstPersonPersonalPronounHasPersonAndNoGender()
    {
        var a = Analyze(Word(1, "ἐγὼ"), Entry("ἐγὼ", "P-1NS", 1473));
        Assert.Equal("P-1NS", a.Spec.Code);
        Assert.Equal("Personal pronoun, first, nominative, singular", a.Spec.Describe());
    }

    [Fact]
    public void SharedMiddlePassiveFormKeepsMiddleOrPassive()
    {
        // 2 John 7 ἐρχόμενον (present middle participle in SR); the lexicon says middle-or-passive deponent.
        var word = Word(7, "ἐρχόμενον");
        var a = Analyze(word, Entry("ἐρχόμενον", "V-PNP-ASM", 2064));
        Assert.Equal("V-PNP-ASM", a.Spec.Code);
        Assert.Equal("Verb, present, Middle or Passive deponent, Participle, accusative, singular, masculine", a.Spec.Describe());
    }

    [Fact]
    public void SecondFormOnlyWhenTheLexiconTenseIsTheWordsTense()
    {
        // 2 John 4 εὕρηκα is perfect active; a lexicon entry for a 2nd aorist must not make it "2nd perfect".
        var word = Word(4, "εὕρηκα");
        var a = Analyze(word, Entry("εὕρηκα", "V-2AAI-1S", 2147));
        Assert.Equal("perfect", a.Spec.Tense);
        Assert.False(a.Spec.IsSecondForm);

        var b = Analyze(word, Entry("εὕρηκα", "V-2RAI-1S", 2147));
        Assert.True(b.Spec.IsSecondForm);
    }

    [Fact]
    public void DeponentIsDroppedWhenTheUsfmVoiceIsActive()
    {
        var a = Analyze(Word(1, "ἀγαπῶ"), Entry("ἀγαπῶ", "V-PNI-1S", 25));
        Assert.Equal("V-PAI-1S", a.Spec.Code);
        Assert.True(a.DroppedDeponent);
    }

    [Fact]
    public void NoEntryFallsBackToTheTableForPronouns()
    {
        var a = Analyze(Word(1, "οὓς"));
        Assert.Equal(AnalysisOutcome.Fallback, a.Outcome);
        Assert.Equal("no-lexicon-entry", a.FallbackReason);
        Assert.Equal("table", a.FallbackSource);
        Assert.Equal("R-APM", a.Spec.Code);
    }

    [Fact]
    public void IncompatibleEntryFallsBackToTheLemmaVote()
    {
        // οὗ is a relative pronoun in the text; a lexicon with only the adverb "where" cannot classify it.
        var word = Word(1, "οὓς") with { Text = "οὗ", Morph = "Gr,R,....GMS" };
        var morph = SrMorph.Parse(word.Morph);
        var analyzer = new WordAnalyzer([Entry("οὗ", "ADV", 3757)]);
        Assert.Null(analyzer.Analyze(word, morph, out var reason));
        Assert.Equal("part-of-speech-mismatch", reason);
        var a = WordAnalyzer.Fallback(word, morph, reason!, new Classification("pronoun", "relative"));
        Assert.Equal("lemma", a.FallbackSource);
        Assert.Equal("R-GSM", a.Spec.Code);
    }

    [Fact]
    public void NoEntryAndNoTableUsesTheUsfmPartOfSpeech()
    {
        var a = Analyze(Word(1, "κυρίᾳ"));
        Assert.Equal("usfm", a.FallbackSource);
        Assert.Equal("N-DSF", a.Spec.Code);
    }

    [Fact]
    public void CandidatesPutTheExactSpellingFirstAndIncludeCapitalisedAndElidedForms()
    {
        var analyzer = new WordAnalyzer(
        [
            Entry("Διὰ", "PREP", 1223),
            Entry("διὰ", "PREP", 1223),
            Entry("διʼ", "PREP", 1223),
        ]);
        Assert.Equal(["διὰ", "Διὰ"], analyzer.Candidates("διὰ").Select(c => c.Form));
        Assert.Equal(["διʼ"], analyzer.Candidates("Διʼ").Select(c => c.Form));
    }
}
