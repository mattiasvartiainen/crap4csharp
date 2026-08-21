namespace Crap4CSharp;

public sealed class SourceFileSelector
{
    public IReadOnlyList<string> Select(
        IEnumerable<string> candidateFiles,
        string root,
        IReadOnlyList<string> commandLineFilters,
        AnalysisConfiguration configuration)
    {
        var useConfiguredIncludes = commandLineFilters.Count == 0 && configuration.IncludePatterns.Count > 0;
        var files = candidateFiles
            .Where(path => !IsExcluded(path))
            .Where(path => MatchesCommandLineFilter(path, commandLineFilters))
            .Where(path => !useConfiguredIncludes || configuration.IncludePatterns.Any(pattern => MatchesPattern(root, path, pattern)))
            .Where(path => configuration.ExcludePatterns.All(pattern => !MatchesPattern(root, path, pattern)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return files.Length == 0
            ? throw new FileNotFoundException("No C# source files matched the requested paths.")
            : files;
    }

    internal static bool IsExcluded(string path) => SourceExclusions.IsExcluded(path);

    private static bool MatchesCommandLineFilter(string path, IReadOnlyList<string> filters)
    {
        return filters.Count == 0 || filters.Any(filter =>
            path.Replace(Path.DirectorySeparatorChar, '/')
                .Contains(filter.Replace(Path.DirectorySeparatorChar, '/'), StringComparison.OrdinalIgnoreCase));
    }

    private static bool MatchesPattern(string root, string path, string pattern)
    {
        var normalizedPattern = NormalizePattern(pattern);
        var relativePath = Path.GetRelativePath(root, path).Replace('\\', '/');
        var patternPath = Path.GetFullPath(pattern.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar), root);
        if (!GlobMatcher.ContainsWildcard(patternPath) && Directory.Exists(patternPath))
        {
            var relativeDirectory = Path.GetRelativePath(root, patternPath).Replace('\\', '/').TrimEnd('/');
            return relativePath.Equals(relativeDirectory, StringComparison.OrdinalIgnoreCase)
                || relativePath.StartsWith(relativeDirectory + '/', StringComparison.OrdinalIgnoreCase);
        }

        return GlobMatcher.ToRegex(normalizedPattern).IsMatch(relativePath);
    }

    private static string NormalizePattern(string pattern)
    {
        var normalized = pattern.Replace('\\', '/').Trim();
        while (normalized.StartsWith("./", StringComparison.Ordinal))
        {
            normalized = normalized[2..];
        }

        return normalized;
    }
}
