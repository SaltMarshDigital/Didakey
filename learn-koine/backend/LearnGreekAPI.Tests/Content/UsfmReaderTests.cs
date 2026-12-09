using LearnGreekAPI.Content.Seed;

namespace LearnGreekAPI.Tests.Content;

/// <summary>Plan item C2: the SR-usfm reader, on the real 2 John and on malformed input.</summary>
public class UsfmReaderTests
{
    private static UsfmBook SecondJohn() => UsfmReader.ReadFile(RepoPaths.Usfm("64-2JN.usfm"));

    [Fact]
    public void ReadsSecondJohn()
    {
        var book = SecondJohn();
        Assert.Equal("2JN", book.Code);
        Assert.Equal("Ἰωάννου β", book.Title);
        Assert.Equal(1, book.ChapterCount);
        Assert.Equal(Enumerable.Range(1, 13), book.Verses.Select(v => v.Number));
        Assert.Equal(245, book.Verses.Sum(v => v.Words.Count));
        Assert.Equal(21, book.Verses.Single(v => v.Number == 3).Words.Count);
    }

    [Fact]
    public void ReadsWordAttributesPrefixAndSuffix()
    {
        var verse1 = SecondJohn().Verses[0];
        var first = verse1.Words[0];
        Assert.Equal("Ὁ", first.Text);
        Assert.Equal("ὁ", first.Lemma);
        Assert.Equal("G35880", first.Strong);
        Assert.Equal(3588, first.StrongNumber);
        Assert.Equal(0, first.StrongSuffix);
        Assert.Equal("Gr,E,....NMS", first.Morph);

        var presbyteros = verse1.Words[1];
        Assert.Equal("πρεσβύτερος", presbyteros.Text);
        Assert.Equal("·", presbyteros.Suffix);

        // "(καὶ οὐκ ἐγὼ … ἀλήθειαν)," opens and closes a parenthesis around words.
        Assert.Contains(verse1.Words, w => w.Text == "καὶ" && w.Prefix == "(");
        Assert.Equal("),", verse1.Words[^1].Suffix);
    }

    [Fact]
    public void NomenSacrumMarkIsPartOfThePrefix()
    {
        var verse3 = SecondJohn().Verses.Single(v => v.Number == 3);
        var jesus = verse3.Words.Single(w => w.Text == "Ἰησοῦ");
        Assert.Equal("˚", jesus.Prefix);
        Assert.True(jesus.IsNomenSacrum);
        Assert.Equal("=ιυ", jesus.Koine);
    }

    private const string Header = "\\id TST test\n\\h Τεστ\n\\c 1\n\\p\n";
    private const string Word = "\\w λόγος|lemma=\"λόγος\" x-koine=\"λογοσ\" x-strong=\"G30560\" x-morph=\"Gr,N,....NMS\"\\w*";

    private static UsfmBook Read(string text) => UsfmReader.Read(new StringReader(text), "test.usfm");

    [Fact]
    public void ParagraphMarkBeforeAWordOnTheSameLineIsDropped()
    {
        var book = Read(Header + "\\v 1\n\\p " + Word + ".\n");
        var w = Assert.Single(book.Verses[0].Words);
        Assert.Equal(string.Empty, w.Prefix);
        Assert.Equal(".", w.Suffix);
    }

    [Fact]
    public void OmittedVersesAreSimplyAbsent()
    {
        // The edition has no marker for an omitted verse (Matthew 17:21): verse 2 is just missing.
        var book = Read(Header + "\\v 1\n" + Word + "\n\\v 3\n" + Word + "\n");
        Assert.Equal([1, 3], book.Verses.Select(v => v.Number));
    }

    [Theory]
    [InlineData("\\v 1\n\\q " + Word + "\n", "malformed word line")]
    [InlineData("\\v 1\n" + Word + "\n\\q1 Τεστ\n", "unknown marker")]
    [InlineData("\\v 1\n\\w λόγος|lemma=\"λόγος\" x-koine=\"λογοσ\" x-strong=\"G30560\" x-morph=\"Gr,N,....NMS\" x-new=\"1\"\\w*\n", "unknown word attribute")]
    [InlineData("\\v 1\n\\w λόγος|lemma=\"λόγος\" x-koine=\"λογοσ\" x-strong=\"G3056\" x-morph=\"Gr,N,....NMS\"\\w*\n", "x-strong")]
    [InlineData("\\v 1\n\\w λόγος|lemma=\"λόγος\" x-koine=\"λογοσ\" x-strong=\"G30560\" x-morph=\"Gr,N,....XMS\"\\w*\n", "x-morph")]
    [InlineData("\\v 1\n\\w λόγος|lemma=\"λόγος\" x-strong=\"G30560\" x-morph=\"Gr,N,....NMS\"\\w*\n", "missing")]
    [InlineData("\\v 1\n˚" + Word + "\n", "nomen sacrum")]
    [InlineData(Word + "\n", "outside a verse")]
    [InlineData("\\v 2\n" + Word + "\n\\v 1\n" + Word + "\n", "not a verse number greater")]
    [InlineData("\\v 1\n\\v 2\n" + Word + "\n", "has no words")]
    [InlineData("\\v 1\nκαὶ\n", "unexpected text")]
    [InlineData("\\v 1\n" + Word + " x\n", "unexpected character")]
    public void RejectsAnythingUnrecognised(string body, string message)
    {
        var ex = Assert.Throws<UsfmFormatException>(() => Read(Header + body));
        Assert.Contains(message, ex.Message);
    }

    [Fact]
    public void ReadsEveryBookOfTheEdition()
    {
        var books = Directory.GetFiles(Path.Combine(RepoPaths.Root, "SR-usfm"), "*.usfm").Select(UsfmReader.ReadFile).ToList();
        Assert.Equal(27, books.Count);
        Assert.Equal(260, books.Sum(b => b.ChapterCount));
        Assert.Equal(7914, books.Sum(b => b.Verses.Count));
        Assert.Equal(137361, books.Sum(b => b.Verses.Sum(v => v.Words.Count)));
    }
}
