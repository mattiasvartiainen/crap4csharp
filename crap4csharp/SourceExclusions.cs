namespace Crap4CSharp;

/// <summary>
/// Single source of truth for which files are considered build output, source-control
/// metadata, test code, or generated code. Used consistently by <see cref="SourceFileSelector"/>
/// (recursive scan, --project, and --solution modes) and <see cref="ProjectFileReader"/> (default
/// MSBuild compile item enumeration), so a future change to the exclusion policy only needs to be
/// made in one place.
/// </summary>
internal static class SourceExclusions
{
    private static readonly string[] BuildOutputDirectoryNames = ["bin", "obj"];

    private static readonly string[] ExcludedDirectoryNames =
    [
        "bin",
        "obj",
        ".git",
        ".crap4csharp-test-results",
        "test",
        "tests"
    ];

    private static readonly string[] ExcludedFileSuffixes = [".g.cs", ".designer.cs"];

    /// <summary>
    /// True for files under a build-output directory (bin/obj). This mirrors the SDK-style
    /// default item behavior of excluding build output from default compile item globs.
    /// </summary>
    public static bool IsBuildOutput(string path) => HasDirectorySegment(path, BuildOutputDirectoryNames);

    /// <summary>
    /// True for files that should never be analyzed: build output, source-control metadata,
    /// the tool's own results directory, test code, or generated code.
    /// </summary>
    public static bool IsExcluded(string path) =>
        HasDirectorySegment(path, ExcludedDirectoryNames) || HasExcludedSuffix(path);

    private static bool HasDirectorySegment(string path, string[] directoryNames)
    {
        foreach (var segment in path.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var directoryName in directoryNames)
            {
                if (segment.Equals(directoryName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool HasExcludedSuffix(string path)
    {
        foreach (var suffix in ExcludedFileSuffixes)
        {
            if (path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
