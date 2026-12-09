using System.Text.Json;
using System.Text.Json.Serialization;

namespace LearnGreekAPI.Content.Seed;

/// <summary>
/// The seed inputs under a repository root: <c>SR-usfm/*.usfm</c> and the JSON files of
/// <c>content-seed/</c>, whose format is <c>content-seed/README.md</c> (formatVersion 1).
/// </summary>
public sealed class SeedInputs
{
    public const int SupportedFormatVersion = 1;

    public required IReadOnlyList<UsfmBook> UsfmBooks { get; init; }
    public required BooksFile Books { get; init; }
    public required WordUsagesFile WordUsages { get; init; }
    public required VocabularyFile Vocabulary { get; init; }
    public required WordListsFile WordLists { get; init; }
    public required ParadigmsFile Paradigms { get; init; }

    /// <summary><c>learn-koine/src/greek_text/bookRareWords.generated.json</c>, if present (only in a repo checkout).</summary>
    public Dictionary<string, Dictionary<string, int>>? BookRareWords { get; init; }

    /// <summary>SHA-256 over every input file read, for the release note.</summary>
    public required string SourceHash { get; init; }

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
    };

    public static SeedInputs Load(string sourceRoot)
    {
        var root = Path.GetFullPath(sourceRoot);
        var usfmDir = Path.Combine(root, "SR-usfm");
        var seedDir = Path.Combine(root, "content-seed");
        if (!Directory.Exists(usfmDir) || !Directory.Exists(seedDir))
        {
            throw new DirectoryNotFoundException(
                $"'{root}' must contain SR-usfm/ and content-seed/ (pass the repository root, or a folder holding copies of both).");
        }

        using var hash = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        byte[] ReadAndHash(string path)
        {
            var bytes = File.ReadAllBytes(path);
            hash.AppendData(System.Text.Encoding.UTF8.GetBytes(Path.GetFileName(path)));
            hash.AppendData(bytes);
            return bytes;
        }

        var usfmFiles = Directory.GetFiles(usfmDir, "*.usfm").Order(StringComparer.Ordinal).ToArray();
        if (usfmFiles.Length == 0)
        {
            throw new FileNotFoundException($"No .usfm files in {usfmDir}.");
        }

        var books = usfmFiles.Select(f =>
        {
            using var reader = new StreamReader(new MemoryStream(ReadAndHash(f)), System.Text.Encoding.UTF8);
            return UsfmReader.Read(reader, Path.GetFileName(f));
        }).ToList();

        T ReadJson<T>(string name) where T : IVersionedFile
        {
            var path = Path.Combine(seedDir, name);
            var value = JsonSerializer.Deserialize<T>(ReadAndHash(path), Json)
                ?? throw new InvalidDataException($"{path} is empty.");
            if (value.FormatVersion != SupportedFormatVersion)
            {
                throw new InvalidDataException(
                    $"{path} has formatVersion {value.FormatVersion}; this seed reads version {SupportedFormatVersion}.");
            }

            return value;
        }

        var inputs = new
        {
            Books = ReadJson<BooksFile>("books.json"),
            WordUsages = ReadJson<WordUsagesFile>("word-usages.json"),
            Vocabulary = ReadJson<VocabularyFile>("vocabulary.json"),
            WordLists = ReadJson<WordListsFile>("word-lists.json"),
            Paradigms = ReadJson<ParadigmsFile>("paradigms.json"),
        };

        Dictionary<string, Dictionary<string, int>>? rare = null;
        var rarePath = Path.Combine(root, "learn-koine", "src", "greek_text", "bookRareWords.generated.json");
        if (File.Exists(rarePath))
        {
            // Not hashed: it is only compared against, never seeded.
            rare = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, int>>>(File.ReadAllBytes(rarePath));
        }

        return new SeedInputs
        {
            UsfmBooks = books,
            Books = inputs.Books,
            WordUsages = inputs.WordUsages,
            Vocabulary = inputs.Vocabulary,
            WordLists = inputs.WordLists,
            Paradigms = inputs.Paradigms,
            BookRareWords = rare,
            SourceHash = Convert.ToHexStringLower(hash.GetHashAndReset()),
        };
    }
}

public interface IVersionedFile
{
    int FormatVersion { get; }
}

public sealed record SeedIssue(string Code, string Detail);

public sealed record BooksFile(int FormatVersion, List<BookRecord> Books) : IVersionedFile;

public sealed record BookRecord(
    short Id,
    string UsfmCode,
    string UsfmFile,
    string Name,
    string GreekShortTitle,
    short SortOrder,
    List<int> ChapterVerseCounts);

public sealed record WordUsagesFile(int FormatVersion, int Count, List<WordUsageRecord> Entries) : IVersionedFile;

public sealed record WordUsageRecord(
    string Form,
    string? Code,
    string? Description,
    string? Gn,
    string? Gloss,
    List<SeedIssue>? Issues);

public sealed record VocabularyFile(int FormatVersion, int Count, List<VocabularyRecord> Entries) : IVersionedFile;

public sealed record VocabularyRecord(
    int SortOrder,
    int Line,
    string Headword,
    string? Gloss,
    int? Frequency,
    string? Raw,
    List<int>? DuplicateLines,
    List<SeedIssue>? Issues);

public sealed record WordListsFile(int FormatVersion, List<WordListRecord> Lists) : IVersionedFile;

public sealed record WordListRecord(string Id, string Source, string ValueType, int Count, List<WordListItemRecord> Items);

public sealed record WordListItemRecord(int SortOrder, string Form, JsonElement Value, List<SeedIssue>? Issues);

public sealed record ParadigmsFile(int FormatVersion, int Count, int CellCount, List<ParadigmRecord> Paradigms) : IVersionedFile;

public sealed record ParadigmRecord(
    string Id,
    string SourceIdentifier,
    string Name,
    string Kind,
    string? Tense,
    bool IsSecondForm,
    string? Voice,
    string? Mood,
    string RowAxis,
    string ColumnAxis,
    short SortOrder,
    List<ParadigmCellRecord> Cells);

public sealed record ParadigmCellRecord(
    string RowKey,
    string ColumnKey,
    string SourceKey,
    string Form,
    bool IsBlank,
    List<ParadigmSegmentRecord> Segments);

public sealed record ParadigmSegmentRecord(string Type, string Text);
