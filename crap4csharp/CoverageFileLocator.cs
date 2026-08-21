namespace Crap4CSharp;

public static class CoverageFileLocator
{
    public const string DefaultResultsDirectoryName = ".crap4csharp-test-results";

    public static string PrepareDefaultResultsDirectory(string root)
    {
        var rootPath = Path.GetFullPath(root);
        var resultsPath = Path.GetFullPath(Path.Combine(rootPath, DefaultResultsDirectoryName));
        var rootPrefix = rootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!resultsPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The coverage results directory must be inside the analysis root.");
        }

        if (Directory.Exists(resultsPath))
        {
            Directory.Delete(resultsPath, recursive: true);
        }

        Directory.CreateDirectory(resultsPath);
        return resultsPath;
    }

    public static string FindFreshCoverageFile(string root, DateTime startedAtUtc, string? searchRoot = null)
    {
        return FindFreshCoverageFiles(root, startedAtUtc, searchRoot)
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .First();
    }

    public static IReadOnlyList<string> FindFreshCoverageFiles(string root, DateTime startedAtUtc, string? searchRoot = null)
    {
        var directory = Path.GetFullPath(searchRoot ?? root);
        var coverageFiles = Directory.EnumerateFiles(directory, "coverage.cobertura.xml", SearchOption.AllDirectories)
            .Where(path => !IsUnderBinDirectory(path))
            .Where(path => File.GetLastWriteTimeUtc(path) >= startedAtUtc)
            .OrderBy(path => path, PathComparer.Instance)
            .ToArray();

        return coverageFiles.Length > 0
            ? coverageFiles
            : throw new FileNotFoundException(
            "No fresh coverage.cobertura.xml was found. Add coverlet.collector to a test project, ensure the test command emits Cobertura XML, or pass --coverage <path>.");
    }

    private static bool IsUnderBinDirectory(string path) => path.Contains(
        $"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}",
        StringComparison.OrdinalIgnoreCase);
}

