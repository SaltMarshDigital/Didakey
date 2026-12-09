using System.Text;
using LearnGreekAPI.Content;

namespace LearnGreekAPI.Tests;

/// <summary>Plan item C2: the Greek keys of content-schema.md section 2.2.</summary>
public class GreekTextTests
{
    // Written with escapes so the test does not depend on how an editor normalises the file.
    private const string AlphaOxia = "ά";  // ά with oxia
    private const string AlphaTonos = "ά"; // ά with tonos

    [Fact]
    public void Normalize_FoldsOxiaIntoTonos()
    {
        Assert.Equal(AlphaTonos, GreekText.Normalize(AlphaOxia));
        Assert.Equal("ἀγ" + AlphaTonos + "πη", GreekText.Normalize("ἀγ" + AlphaOxia + "πη"));
    }

    [Fact]
    public void Normalize_ComposesDecomposedText()
    {
        var decomposed = "λόγος".Normalize(NormalizationForm.FormD);
        Assert.NotEqual("λόγος", decomposed);
        Assert.Equal("λόγος", GreekText.Normalize(decomposed));
    }

    [Fact]
    public void OxiaAndTonos_GiveTheSameKeys()
    {
        var oxia = "ἀγ" + AlphaOxia + "πη";
        var tonos = "ἀγ" + AlphaTonos + "πη";

        Assert.Equal(GreekText.MatchKey(tonos), GreekText.MatchKey(oxia));
        Assert.Equal(GreekText.FoldKey(tonos), GreekText.FoldKey(oxia));
        Assert.Equal("ἀγ" + AlphaTonos + "πη", GreekText.MatchKey(oxia));
    }

    [Theory]
    [InlineData("Ἰησοῦς", "ἰησοῦς", "ιησουσ")]
    [InlineData("Τὸν", "τὸν", "τον")]
    [InlineData("Θεόφιλε", "θεόφιλε", "θεοφιλε")]
    [InlineData("Ὅτι", "ὅτι", "οτι")]
    [InlineData("ᾬδῃ", "ᾤδῃ", "ωδη")] // capital omega with psili, oxia and prosgegrammeni
    public void Capitals_AreLowerCased(string input, string matchKey, string foldKey)
    {
        Assert.Equal(matchKey, GreekText.MatchKey(input));
        Assert.Equal(foldKey, GreekText.FoldKey(input));
    }

    [Fact]
    public void ElidedForms_KeepTheElisionMarkInMatchKeyOnly()
    {
        Assert.Equal("διʼ", GreekText.MatchKey("διʼ"));
        Assert.Equal("διʼ", GreekText.MatchKey("Διʼ"));
        Assert.Equal("δι", GreekText.FoldKey("διʼ"));

        Assert.Equal("ἀπʼ", GreekText.MatchKey("ἀπʼ"));
        Assert.Equal("απ", GreekText.FoldKey("ἀπʼ"));

        // The elided form and the full form stay distinct for exact look-ups.
        Assert.NotEqual(GreekText.MatchKey("διά"), GreekText.MatchKey("διʼ"));
    }

    [Fact]
    public void RightSingleQuotationMark_IsPunctuationNotElision()
    {
        // The SR text uses ’ (U+2019) only as a closing quotation mark: αὐτοῦ’.
        Assert.Equal("αὐτοῦ", GreekText.MatchKey("αὐτοῦ’"));
        Assert.Equal("δι", GreekText.MatchKey("δι’"));
    }

    [Fact]
    public void FinalSigma_StaysInMatchKey_AndFoldsInFoldKey()
    {
        Assert.Equal("λόγος", GreekText.MatchKey("λόγος"));
        Assert.Equal("λογοσ", GreekText.FoldKey("λόγος"));
        Assert.Equal("σωτήρ", GreekText.MatchKey("σωτήρ"));
        Assert.Equal("σωτηρ", GreekText.FoldKey("σωτήρ"));
    }

    [Fact]
    public void AllCapitals_GetAFinalSigmaInMatchKey()
    {
        Assert.Equal("λογος", GreekText.MatchKey("ΛΟΓΟΣ"));
        Assert.Equal(GreekText.FoldKey("λόγος"), GreekText.FoldKey("ΛΟΓΟΣ"));
        Assert.Equal("ἰησους", GreekText.MatchKey("ἸΗΣΟΥΣ"));
        // A capital sigma inside a word stays medial.
        Assert.Equal("σοφος", GreekText.MatchKey("ΣΟΦΟΣ"));
    }

    [Fact]
    public void FinalSigma_IsDetectedBeforeTrailingPunctuation()
    {
        Assert.Equal("λογος", GreekText.MatchKey("ΛΟΓΟΣ,"));
        Assert.Equal("λογος", GreekText.MatchKey("ΛΟΓΟΣ.”"));
    }

    [Theory]
    [InlineData("πνεῦμά", "πνευμα")] // stray combining acute
    [InlineData("προϊδοῦσα", "προιδουσα")] // diaeresis
    [InlineData("Ἠσαΐας", "ησαιασ")] // diaeresis with tonos
    [InlineData("ᾠδῇ", "ωδη")] // iota subscripts
    [InlineData("τῷ", "τω")] // iota subscript with perispomeni
    [InlineData("ῥῆμα", "ρημα")] // rough breathing on rho
    public void FoldKey_StripsAllCombiningMarks(string input, string expected)
    {
        Assert.Equal(expected, GreekText.FoldKey(input));
    }

    [Fact]
    public void MatchKey_KeepsDiaeresisAndIotaSubscript()
    {
        Assert.Equal("προϊδοῦσα", GreekText.MatchKey("προϊδοῦσα"));
        Assert.Equal("τῷ", GreekText.MatchKey("τῷ"));
    }

    [Theory]
    [InlineData("˚Ἰησοῦς", "ἰησοῦς")]
    [InlineData("˚Χριστός’,", "χριστός")]
    [InlineData("“Ἐγὼ", "ἐγὼ")]
    [InlineData("(καὶ", "καὶ")]
    [InlineData("αὐτοῦ.”", "αὐτοῦ")]
    [InlineData("ἐστιν;", "ἐστιν")]
    [InlineData("λέγει·", "λέγει")]
    [InlineData("λέγει·", "λέγει")] // Greek ano teleia
    [InlineData("τί;", "τί")] // Greek question mark
    [InlineData("ἰδοὺ!", "ἰδοὺ")]
    [InlineData("‘˚Κύριον’", "κύριον")]
    [InlineData("–ἀλλὰ…", "ἀλλὰ")]
    [InlineData("δόξα｜", "δόξα")]
    [InlineData("  λόγος\t", "λόγος")]
    public void MatchKey_RemovesSurroundingPunctuation(string input, string expected)
    {
        Assert.Equal(expected, GreekText.MatchKey(input));
    }

    [Fact]
    public void PunctuatedElidedForm_KeepsOnlyTheElisionMark()
    {
        Assert.Equal("διʼ", GreekText.MatchKey("“Διʼ,"));
        Assert.Equal("δι", GreekText.FoldKey("“Διʼ,"));
    }

    [Fact]
    public void Keys_AreNfc()
    {
        var input = "Ἰησοῦς".Normalize(NormalizationForm.FormD);
        var matchKey = GreekText.MatchKey(input);
        Assert.True(matchKey.IsNormalized(NormalizationForm.FormC));
        Assert.Equal("ἰησοῦς", matchKey);
    }

    [Fact]
    public void IsPunctuation_DoesNotTreatTheElisionMarkOrLettersAsPunctuation()
    {
        Assert.False(GreekText.IsPunctuation('ʼ'));
        Assert.False(GreekText.IsPunctuation('α'));
        Assert.True(GreekText.IsPunctuation('˚'));
        Assert.True(GreekText.IsPunctuation('·'));
        Assert.True(GreekText.IsPunctuation('’'));
    }

    [Fact]
    public void EmptyInput_GivesEmptyKeys()
    {
        Assert.Equal(string.Empty, GreekText.MatchKey(string.Empty));
        Assert.Equal(string.Empty, GreekText.FoldKey("˚,"));
    }
}
