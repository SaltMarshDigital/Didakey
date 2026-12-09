namespace LearnGreekAPI.Tests.Content;

/// <summary>Finds the repository root (the folder holding <c>SR-usfm/</c> and <c>content-seed/</c>).</summary>
internal static class RepoPaths
{
    public static string Root { get; } = FindRoot();

    public static string Usfm(string file) => Path.Combine(Root, "SR-usfm", file);

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "SR-usfm")) && Directory.Exists(Path.Combine(dir.FullName, "content-seed")))
            {
                return dir.FullName;
            }
        }

        throw new DirectoryNotFoundException("No folder above the test binaries holds SR-usfm/ and content-seed/.");
    }
}
