using System.Globalization;
using System.Text;

namespace LearnGreekAPI.Content.Seed;

/// <summary>
/// <c>LearnGreekAPI --seed-content --source &lt;dir&gt; [--reseed [--discard-edits]] [--report &lt;file&gt;] [--dry-run]</c>.
/// <c>&lt;dir&gt;</c> holds <c>SR-usfm/</c> and <c>content-seed/</c> (the repository root, or a copy of both).
/// Prints the seed report; <c>--report</c> also writes the full report (every fallback word) to a file.
/// <c>--dry-run</c> builds everything and prints the report without a database.
/// </summary>
public static class SeedContentCommand
{
    public const string Flag = "--seed-content";

    public static bool IsRequested(string[] args) => args.Contains(Flag);

    public static async Task<int> RunAsync(string[] args, string? connectionString, TextWriter output, TextWriter error)
    {
        string? source = null, reportPath = null;
        bool reseed = false, discardEdits = false, dryRun = false;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case Flag:
                    break;
                case "--source" when i + 1 < args.Length:
                    source = args[++i];
                    break;
                case "--report" when i + 1 < args.Length:
                    reportPath = args[++i];
                    break;
                case "--reseed":
                    reseed = true;
                    break;
                case "--discard-edits":
                    discardEdits = true;
                    break;
                case "--dry-run":
                    dryRun = true;
                    break;
                default:
                    await error.WriteLineAsync($"Unknown or incomplete argument '{args[i]}'.");
                    await error.WriteLineAsync("Usage: LearnGreekAPI --seed-content --source <dir with SR-usfm/ and content-seed/> [--reseed [--discard-edits]] [--report <file>] [--dry-run]");
                    return 2;
            }
        }

        if (source is null)
        {
            await error.WriteLineAsync("--seed-content needs --source <dir>: the folder that holds SR-usfm/ and content-seed/.");
            return 2;
        }

        if (discardEdits && !reseed)
        {
            await error.WriteLineAsync("--discard-edits only applies with --reseed.");
            return 2;
        }

        try
        {
            ContentSeedReport report;
            if (dryRun)
            {
                report = ContentSeeder.DryRun(source);
            }
            else
            {
                if (string.IsNullOrWhiteSpace(connectionString))
                {
                    await error.WriteLineAsync("Database connection is not configured (ConnectionStrings:DefaultConnection).");
                    return 2;
                }

                report = await ContentSeeder.SeedAsync(connectionString, source, new ContentSeedOptions { Reseed = reseed, DiscardEdits = discardEdits });
            }

            report.Write(output, full: false);
            if (reportPath is not null)
            {
                await using var file = new StreamWriter(reportPath, false, new UTF8Encoding(false));
                report.Write(file, full: true);
                await output.WriteLineAsync($"Full report written to {Path.GetFullPath(reportPath)}.");
            }

            await output.WriteLineAsync(dryRun
                ? "Dry run complete; nothing was written."
                : string.Create(CultureInfo.InvariantCulture, $"Content seeded: version {report.ContentVersion}."));
            return 0;
        }
        catch (ContentSeedRefusedException ex)
        {
            await error.WriteLineAsync("Seed refused: " + ex.Message);
            return 3;
        }
    }
}
