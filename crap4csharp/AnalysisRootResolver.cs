namespace Crap4CSharp;

public static class AnalysisRootResolver
{
    public static string ResolveExplicitFile(string currentDirectory, string path, string optionName, params string[] extensions)
    {
        var fullPath = Path.GetFullPath(path, currentDirectory);
        if (!File.Exists(fullPath))
        {
            throw new ArgumentException($"{optionName} path does not exist: {path}");
        }

        if (extensions.Length > 0 && !extensions.Contains(Path.GetExtension(fullPath), StringComparer.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"{optionName} path must have one of these extensions: {string.Join(", ", extensions)}.");
        }

        return Path.GetDirectoryName(fullPath)!;
    }

    public static string Resolve(string currentDirectory, IReadOnlyList<string> pathArguments)
    {
        var candidateDirectories = pathArguments
            .Where(Path.IsPathRooted)
            .Select(GetExistingDirectory)
            .Where(path => path is not null)
            .Select(path => path!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (candidateDirectories.Length == 0)
        {
            return Path.GetFullPath(currentDirectory);
        }

        var common = new DirectoryInfo(candidateDirectories[0]);
        foreach (var candidate in candidateDirectories.Skip(1))
        {
            while (common is not null && !IsSameOrDescendant(candidate, common.FullName))
            {
                common = common.Parent!;
            }
        }

        return common?.FullName ?? Path.GetPathRoot(candidateDirectories[0])!;
    }

    private static string? GetExistingDirectory(string path)
    {
        var fullPath = Path.GetFullPath(path);
        if (Directory.Exists(fullPath))
        {
            return fullPath;
        }

        return File.Exists(fullPath) ? Path.GetDirectoryName(fullPath) : null;
    }

    private static bool IsSameOrDescendant(string path, string directory)
    {
        var normalizedPath = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var normalizedDirectory = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return normalizedPath.Equals(normalizedDirectory, StringComparison.OrdinalIgnoreCase)
            || normalizedPath.StartsWith(normalizedDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }
}
