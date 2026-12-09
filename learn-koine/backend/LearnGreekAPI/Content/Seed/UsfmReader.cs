using System.Globalization;
using System.Text.RegularExpressions;

namespace LearnGreekAPI.Content.Seed;

/// <summary>One book of <c>SR-usfm/</c>.</summary>
public sealed record UsfmBook(string FileName, string Code, string Title, IReadOnlyList<UsfmVerse> Verses)
{
    public int ChapterCount => Verses.Count == 0 ? 0 : Verses.Max(v => v.Chapter);
}

public sealed record UsfmVerse(int Chapter, int Number, IReadOnlyList<UsfmWord> Words);

/// <summary>
/// One <c>\w</c> word. <see cref="Text"/> is the spelling inside the marker (letters and the
/// elision mark U+02BC only); <see cref="Prefix"/> and <see cref="Suffix"/> are the marks
/// outside it on the same line (the nomen sacrum mark <c>˚</c> is part of the prefix).
/// Strings are as in the file; the seed normalises them.
/// </summary>
public sealed record UsfmWord(
    string Text,
    string Prefix,
    string Suffix,
    string Lemma,
    string Koine,
    string Strong,
    string Morph,
    int LineNumber)
{
    public bool IsNomenSacrum => Prefix.Contains(GreekText.NomenSacrumMark);

    /// <summary>Strong's number without the fifth (disambiguating) digit: <c>G24240</c> → 2424.</summary>
    public int StrongNumber => int.Parse(Strong.AsSpan(1, Strong.Length - 2), CultureInfo.InvariantCulture);

    /// <summary>The fifth digit of <c>x-strong</c>: <c>G41395</c> → 5.</summary>
    public short StrongSuffix => (short)(Strong[^1] - '0');
}

public sealed class UsfmFormatException(string file, int line, string message)
    : FormatException($"{file}:{line}: {message}")
{
    public string File { get; } = file;
    public int Line { get; } = line;
}

/// <summary>
/// Reads the SR Greek New Testament USFM files. Written against every marker and attribute
/// form that occurs in <c>SR-usfm/</c>: the header markers <c>\id \rem \usfm \ide \h \toc1
/// \mt1</c>, <c>\c</c>, <c>\p</c> (alone or before a word on the same line), <c>\v</c> on its
/// own line, and one <c>\w text|lemma="" x-koine="" x-strong="" x-morph=""\w*</c> per line with
/// punctuation before and after. Anything else (another marker, an unknown attribute, a
/// malformed <c>x-morph</c> or <c>x-strong</c>, a word outside a verse, a verse number that
/// does not increase) throws <see cref="UsfmFormatException"/> rather than being skipped.
/// Omitted verses are simply absent: the edition has no marker for them.
/// </summary>
public static partial class UsfmReader
{
    private static readonly HashSet<string> HeaderMarkers = ["id", "rem", "usfm", "ide", "h", "toc1", "mt1"];
    private static readonly string[] WordAttributes = ["lemma", "x-koine", "x-strong", "x-morph"];

    [GeneratedRegex(@"^(?<pre>[^\\]*)\\w (?<text>[^|\\]+)\|(?<attrs>[^\\]*)\\w\*(?<suf>[^\\]*)$")]
    private static partial Regex WordLine();

    [GeneratedRegex(@"\G\s*(?<key>[a-z][a-z0-9-]*)=""(?<value>[^""]*)""")]
    private static partial Regex Attribute();

    [GeneratedRegex(@"^G\d{5}$")]
    private static partial Regex StrongPattern();

    public static UsfmBook ReadFile(string path)
    {
        using var reader = new StreamReader(path, System.Text.Encoding.UTF8);
        return Read(reader, Path.GetFileName(path));
    }

    public static UsfmBook Read(TextReader reader, string fileName)
    {
        string? code = null;
        string? title = null;
        var verses = new List<UsfmVerse>();
        List<UsfmWord>? words = null;
        int chapter = 0, verse = 0, lineNumber = 0;
        string? line;

        void Fail(string message) => throw new UsfmFormatException(fileName, lineNumber, message);

        while ((line = reader.ReadLine()) is not null)
        {
            lineNumber++;
            var rest = line.TrimEnd();

            // A paragraph mark carries no content of its own; it may stand alone or open a word line.
            while (rest.StartsWith(@"\p") && (rest.Length == 2 || rest[2] == ' '))
            {
                if (chapter == 0)
                {
                    Fail(@"\p before the first \c");
                }

                rest = rest[2..].TrimStart();
            }

            if (rest.Length == 0)
            {
                continue;
            }

            if (rest.Contains(@"\w "))
            {
                if (words is null)
                {
                    Fail("word outside a verse");
                }

                words!.Add(ParseWord(rest, lineNumber, Fail));
                continue;
            }

            if (!rest.StartsWith('\\'))
            {
                Fail($"unexpected text '{rest}'");
            }

            var space = rest.IndexOf(' ');
            var marker = space < 0 ? rest[1..] : rest[1..space];
            var value = space < 0 ? string.Empty : rest[(space + 1)..].Trim();

            if (HeaderMarkers.Contains(marker))
            {
                if (chapter != 0)
                {
                    Fail($@"header marker \{marker} after the first chapter");
                }

                if (marker == "id")
                {
                    code = value.Split(' ')[0];
                }
                else if (marker == "h")
                {
                    title = value;
                }

                continue;
            }

            switch (marker)
            {
                case "c":
                    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var c) || c != chapter + 1)
                    {
                        Fail($@"\c '{value}' does not follow chapter {chapter}");
                    }

                    Close();
                    chapter = c;
                    verse = 0;
                    break;
                case "v":
                    if (chapter == 0)
                    {
                        Fail(@"\v before the first \c");
                    }

                    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var v) || v <= verse)
                    {
                        Fail($@"\v '{value}' is not a verse number greater than {verse}");
                    }

                    Close();
                    verse = v;
                    words = [];
                    break;
                default:
                    Fail($@"unknown marker \{marker}");
                    break;
            }
        }

        Close();
        if (code is null || title is null)
        {
            throw new UsfmFormatException(fileName, lineNumber, @"missing \id or \h");
        }

        return new UsfmBook(fileName, code, title, verses);

        void Close()
        {
            if (words is null)
            {
                return;
            }

            if (words.Count == 0)
            {
                Fail($"verse {chapter}:{verse} has no words");
            }

            verses.Add(new UsfmVerse(chapter, verse, words));
            words = null;
        }
    }

    private static UsfmWord ParseWord(string line, int lineNumber, Action<string> fail)
    {
        var m = WordLine().Match(line);
        if (!m.Success)
        {
            fail($"malformed word line '{line}'");
        }

        var prefix = m.Groups["pre"].Value;
        var suffix = m.Groups["suf"].Value;
        var text = m.Groups["text"].Value;
        foreach (var ch in prefix + suffix)
        {
            if (!GreekText.IsPunctuation(ch) || char.IsWhiteSpace(ch))
            {
                fail($"unexpected character U+{(int)ch:X4} around a word");
            }
        }

        foreach (var ch in text)
        {
            if (!char.IsLetter(ch) && ch != GreekText.ElisionMark
                && CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                fail($"unexpected character U+{(int)ch:X4} in word '{text}'");
            }
        }

        var attrs = new Dictionary<string, string>();
        var attrText = m.Groups["attrs"].Value;
        var pos = 0;
        foreach (Match a in Attribute().Matches(attrText))
        {
            if (a.Index != pos)
            {
                break;
            }

            var key = a.Groups["key"].Value;
            if (!WordAttributes.Contains(key))
            {
                fail($"unknown word attribute '{key}'");
            }

            if (!attrs.TryAdd(key, a.Groups["value"].Value))
            {
                fail($"duplicate word attribute '{key}'");
            }

            pos = a.Index + a.Length;
        }

        if (attrText[pos..].Trim().Length != 0)
        {
            fail($"cannot read word attributes '{attrText}'");
        }

        foreach (var key in WordAttributes)
        {
            if (!attrs.ContainsKey(key) || attrs[key].Length == 0)
            {
                fail($"word attribute '{key}' missing or empty");
            }
        }

        if (!StrongPattern().IsMatch(attrs["x-strong"]))
        {
            fail($"x-strong '{attrs["x-strong"]}' is not G followed by five digits");
        }

        var morph = attrs["x-morph"];
        if (SrMorph.TryParse(morph) is null)
        {
            fail($"x-morph '{morph}' is not a known SR morphology code");
        }

        var nomenSacrum = prefix.Contains(GreekText.NomenSacrumMark);
        if (nomenSacrum != attrs["x-koine"].StartsWith('='))
        {
            fail($"nomen sacrum mark and x-koine '{attrs["x-koine"]}' disagree");
        }

        return new UsfmWord(text, prefix, suffix, attrs["lemma"], attrs["x-koine"], attrs["x-strong"], morph, lineNumber);
    }
}
