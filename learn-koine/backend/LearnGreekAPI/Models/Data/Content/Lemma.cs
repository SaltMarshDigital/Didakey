namespace LearnGreekAPI.Models.Data.Content;

public class Lemma : IContentRow
{
    public int Id { get; set; }

    /// <summary>NFC lemma from the USFM, e.g. <c>λόγος</c>.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary><see cref="LearnGreekAPI.Content.GreekText.MatchKey"/> of <see cref="Text"/>.</summary>
    public string MatchKey { get; set; } = string.Empty;

    /// <summary><see cref="LearnGreekAPI.Content.GreekText.FoldKey"/> of <see cref="Text"/>.</summary>
    public string FoldKey { get; set; } = string.Empty;

    public int StrongNumber { get; set; }

    /// <summary>Fifth USFM Strong's digit; 0 for nearly all lemmas (G4139.5 has 5).</summary>
    public short StrongSuffix { get; set; }

    public string? PartOfSpeech { get; set; }
    public string Gloss { get; set; } = string.Empty;
    public int Frequency { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public int UpdatedInVersion { get; set; }
}
