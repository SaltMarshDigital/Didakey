using System.Globalization;
using System.Text;

namespace LearnGreekAPI.Content;

/// <summary>
/// Normalisation and comparison keys for Greek text (content-schema.md section 2.2).
/// The seed stores these keys; the API computes them from query parameters the same way.
/// </summary>
/// <remarks>
/// <para>
/// <b>What counts as punctuation</b> (removed by <see cref="MatchKey"/> and <see cref="FoldKey"/>).
/// The set was chosen by listing every character that appears around the words of
/// <c>SR-usfm/*.usfm</c> (outside the <c>\w … \w*</c> markers) and in the bundled text
/// (<c>learn-koine/src/greek_text/</c>), and by comparing with <c>removePunctuation</c> in
/// <c>parseLexicon.js</c>. Inside a USFM word the only non-letter is the elision mark
/// U+02BC; around words the text uses <c>, . ; : ! · ( ) “ ” ‘ ’ – …</c> and the nomen
/// sacrum mark <c>˚</c> (U+02DA), and the bundled text also uses <c>｜</c> (U+FF5C) as a
/// separator. A character is removed when it is:
/// </para>
/// <list type="bullet">
/// <item>any Unicode punctuation (categories Pc, Pd, Ps, Pe, Pi, Pf, Po). This covers all the
/// marks above except <c>˚</c>, including <c>’</c> (U+2019), which the text uses only as a
/// closing quotation mark, never for elision, and the Greek ano teleia U+0387 and question
/// mark U+037E (NFC turns them into U+00B7 and <c>;</c>);</item>
/// <item>the nomen sacrum mark <c>˚</c> (U+02DA, a modifier symbol);</item>
/// <item>the ASCII symbols that <c>removePunctuation</c> also strips: <c>$ + &lt; = &gt; ^ ` | ~</c>,
/// and <c>｜</c> (U+FF5C);</item>
/// <item>white space.</item>
/// </list>
/// <para>
/// The elision mark <c>ʼ</c> (U+02BC, a modifier letter) is <b>not</b> punctuation: it is
/// part of the word (<c>διʼ</c>) and is kept by <see cref="MatchKey"/>. Letters, combining
/// marks and digits are kept.
/// </para>
/// </remarks>
public static class GreekText
{
    /// <summary>The elision mark, U+02BC MODIFIER LETTER APOSTROPHE.</summary>
    public const char ElisionMark = 'ʼ';

    /// <summary>The nomen sacrum mark used by the SR text, U+02DA RING ABOVE.</summary>
    public const char NomenSacrumMark = '˚';

    private const char Sigma = 'σ';
    private const char FinalSigma = 'ς';

    private static readonly HashSet<char> ExtraPunctuation =
        [NomenSacrumMark, '$', '+', '<', '=', '>', '^', '`', '|', '~', '｜'];

    /// <summary>Unicode NFC. Also folds oxia (U+1F71 …) into tonos (U+03AC …).</summary>
    public static string Normalize(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Normalize(NormalizationForm.FormC);
    }

    /// <summary>True when <paramref name="c"/> is removed from keys (see the remarks on <see cref="GreekText"/>).</summary>
    public static bool IsPunctuation(char c)
    {
        if (c == ElisionMark)
        {
            return false;
        }

        if (char.IsWhiteSpace(c) || ExtraPunctuation.Contains(c))
        {
            return true;
        }

        return char.GetUnicodeCategory(c) is
            UnicodeCategory.ConnectorPunctuation or
            UnicodeCategory.DashPunctuation or
            UnicodeCategory.OpenPunctuation or
            UnicodeCategory.ClosePunctuation or
            UnicodeCategory.InitialQuotePunctuation or
            UnicodeCategory.FinalQuotePunctuation or
            UnicodeCategory.OtherPunctuation;
    }

    /// <summary>
    /// Key for exact look-ups: NFC, lower case, punctuation removed, elision mark kept,
    /// final sigma kept. A word-final <c>σ</c> (as produced by lower-casing a capital
    /// <c>Σ</c>, e.g. in <c>ΛΟΓΟΣ</c>) becomes <c>ς</c>, so all-capital input matches.
    /// </summary>
    public static string MatchKey(string text)
    {
        // Final sigma is fixed before punctuation and spaces are removed, while word ends are still visible.
        var lower = new StringBuilder(Normalize(text).ToLowerInvariant());
        FixFinalSigma(lower);

        var sb = new StringBuilder(lower.Length);
        foreach (var chunk in lower.GetChunks())
        {
            foreach (var c in chunk.Span)
            {
                if (!IsPunctuation(c))
                {
                    sb.Append(c);
                }
            }
        }

        return Normalize(sb.ToString());
    }

    /// <summary>
    /// Key for accent-insensitive search: <see cref="MatchKey"/> with every combining mark
    /// removed (accents, breathings, diaeresis, iota subscript), <c>ς</c> folded to <c>σ</c>
    /// and the elision mark removed.
    /// </summary>
    public static string FoldKey(string text)
    {
        var decomposed = MatchKey(text).Normalize(NormalizationForm.FormD);

        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (c == ElisionMark || CharUnicodeInfo.GetUnicodeCategory(c) is
                UnicodeCategory.NonSpacingMark or
                UnicodeCategory.SpacingCombiningMark or
                UnicodeCategory.EnclosingMark)
            {
                continue;
            }

            sb.Append(c == FinalSigma ? Sigma : c);
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Turns each <c>σ</c> that ends a word (no letter follows it) into <c>ς</c>.</summary>
    private static void FixFinalSigma(StringBuilder sb)
    {
        for (var i = 0; i < sb.Length; i++)
        {
            if (sb[i] != Sigma)
            {
                continue;
            }

            // Skip combining marks after the sigma (none in real text, but keep the rule simple).
            var j = i + 1;
            while (j < sb.Length && CharUnicodeInfo.GetUnicodeCategory(sb[j]) == UnicodeCategory.NonSpacingMark)
            {
                j++;
            }

            if (j == sb.Length || !char.IsLetter(sb[j]))
            {
                sb[i] = FinalSigma;
            }
        }
    }
}
