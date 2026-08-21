using System.Collections.Concurrent;

namespace Crap4CSharp;

public sealed class CoverageData
{
    private readonly Dictionary<string, List<CoveredLine>> linesByFile;
    private readonly NormalizedKey[] normalizedKeys;
    private readonly ILookup<string, string> keysByFileName;
    private readonly ConcurrentDictionary<string, CoverageMatch> matchCache = new(StringComparer.Ordinal);

    private CoverageData(
        Dictionary<string, List<CoveredLine>> linesByFile,
        string? reportDirectory,
        string? projectRoot)
    {
        this.linesByFile = linesByFile;

        // Normalizing coverage keys and grouping them by filename is done once here, rather
        // than on every GetCoverage call, since a large Cobertura report combined with a
        // large method count would otherwise repeat the same normalization work O(methods)
        // times per coverage entry.
        normalizedKeys = linesByFile.Keys
            .Select(key => new NormalizedKey(key, ResolvePaths(key, reportDirectory, projectRoot)))
            .ToArray();
        keysByFileName = normalizedKeys.ToLookup(
            entry => GetFileName(entry.RawPath),
            entry => entry.Original,
            StringComparer.OrdinalIgnoreCase);
    }

    public static CoverageData Load(string path, string? projectRoot = null) =>
        new CoberturaCoverageReader().Read(path, projectRoot);

    internal static CoverageData Create(
        Dictionary<string, List<CoveredLine>> linesByFile,
        string? reportDirectory = null,
        string? projectRoot = null) =>
        new(linesByFile, reportDirectory, projectRoot);

    public double? GetCoverage(string sourceFile, int startLine, int endLine)
    {
        var match = GetMatch(sourceFile);
        var matching = match.Keys
            .SelectMany(key => linesByFile[key])
            .Where(line => line.Number >= startLine && line.Number <= endLine)
            .GroupBy(line => line.Number)
            .Select(group => group.Any(line => line.Hit))
            .ToArray();

        return matching.Length == 0 ? null : matching.Count(hit => hit) / (double)matching.Length;
    }

    internal double? GetCoverage(string sourceFile, IReadOnlySet<int> sourceLines)
    {
        if (sourceLines.Count == 0)
        {
            return null;
        }

        var match = GetMatch(sourceFile);
        var matching = match.Keys
            .SelectMany(key => linesByFile[key])
            .Where(line => sourceLines.Contains(line.Number))
            .GroupBy(line => line.Number)
            .Select(group => group.Any(line => line.Hit))
            .ToArray();

        return matching.Length == 0 ? null : matching.Count(hit => hit) / (double)matching.Length;
    }

    public CoverageDiagnostic ExplainCoverage(string sourceFile, int startLine, int endLine)
    {
        var match = GetMatch(sourceFile);
        if (match.Status != CoverageMatchStatus.Matched)
        {
            return new CoverageDiagnostic(sourceFile, match.Status, match.Candidates, match.Message);
        }

        var matchingLines = match.Keys
            .SelectMany(key => linesByFile[key])
            .Where(line => line.Number >= startLine && line.Number <= endLine)
            .Select(line => line.Number)
            .Distinct()
            .Count();
        return matchingLines == 0
            ? new CoverageDiagnostic(sourceFile, CoverageMatchStatus.NoMatchingLines, match.Candidates, $"Coverage matched {match.Keys.Count} file entr{(match.Keys.Count == 1 ? "y" : "ies")}, but no lines were reported in the range {startLine}-{endLine}.")
            : new CoverageDiagnostic(sourceFile, CoverageMatchStatus.Matched, match.Candidates, match.Message);
    }

    private CoverageMatch GetMatch(string sourceFile)
    {
        // Analyze() calls GetCoverage once per method, so the same source file is looked up
        // repeatedly. Cache the resolved coverage match per file instead of recomputing it
        // for every method.
        return matchCache.GetOrAdd(sourceFile, FindMatch);
    }

    private CoverageMatch FindMatch(string sourceFile)
    {
        var sourcePaths = ResolveSourcePaths(sourceFile);

        var suffixMatches = normalizedKeys
            .Where(entry => entry.Paths.Any(path => sourcePaths.Any(source => MatchesSuffix(path, source))))
            .Select(entry => entry.Original)
            .ToArray();
        if (suffixMatches.Length > 0)
        {
            return CoverageMatch.Matched(suffixMatches);
        }

        // Falling back to a filename-only match is only safe when it is unambiguous. Two
        // files with the same name in different folders (for example, two Constants.cs
        // files) must not be silently attributed to the wrong file's coverage lines.
        var filenameMatches = keysByFileName[GetFileName(sourcePaths[0])].ToArray();
        return filenameMatches.Length switch
        {
            1 => CoverageMatch.Matched(filenameMatches),
            > 1 => new CoverageMatch(
                CoverageMatchStatus.AmbiguousFile,
                [],
                filenameMatches,
                $"Coverage has multiple possible files named '{GetFileName(sourcePaths[0])}', so coverage was not attributed."),
            _ => new CoverageMatch(
                CoverageMatchStatus.NoMatchingFile,
                [],
                [],
                $"No coverage entry matched source file '{sourceFile}'.")
        };
    }

    private static IReadOnlyList<string> ResolvePaths(string rawPath, string? reportDirectory, string? projectRoot)
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            NormalizePath(rawPath)
        };
        if (IsAbsolutePath(rawPath))
        {
            return paths.ToArray();
        }

        AddResolvedPath(paths, reportDirectory, rawPath);
        AddResolvedPath(paths, projectRoot, rawPath);
        return paths.ToArray();
    }

    private IReadOnlyList<string> ResolveSourcePaths(string sourceFile)
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            NormalizePath(Path.GetFullPath(sourceFile))
        };
        return paths.ToArray();
    }

    private static void AddResolvedPath(HashSet<string> paths, string? root, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(root))
        {
            return;
        }

        paths.Add(NormalizePath(Path.GetFullPath(relativePath.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar), root)));
    }

    private static string NormalizePath(string path) => path.Replace('\\', '/').Trim().TrimEnd('/');

    private static string GetFileName(string path) =>
        NormalizePath(path).Split('/', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? string.Empty;

    private static bool IsAbsolutePath(string path) =>
        Path.IsPathRooted(path) ||
        (path.Length >= 3 && char.IsLetter(path[0]) && path[1] == ':' && (path[2] == '/' || path[2] == '\\'));

    private static bool MatchesSuffix(string normalizedCoverage, string normalizedSource) =>
        string.Equals(normalizedCoverage, normalizedSource, StringComparison.OrdinalIgnoreCase) ||
        (!IsAbsolutePath(normalizedCoverage) && normalizedSource.EndsWith('/' + normalizedCoverage.TrimStart('/'), StringComparison.OrdinalIgnoreCase));

    private readonly record struct NormalizedKey(string Original, IReadOnlyList<string> Paths)
    {
        public string RawPath => Original;
    }

    private sealed record CoverageMatch(
        CoverageMatchStatus Status,
        IReadOnlyList<string> Keys,
        IReadOnlyList<string> Candidates,
        string Message)
    {
        public static CoverageMatch Matched(IReadOnlyList<string> keys) =>
            new(CoverageMatchStatus.Matched, keys, keys, $"Matched coverage file entr{(keys.Count == 1 ? "y" : "ies")}: {string.Join(", ", keys)}.");
    }

    internal sealed record CoveredLine(int Number, bool Hit);
}

public enum CoverageMatchStatus
{
    Matched,
    NoMatchingFile,
    AmbiguousFile,
    NoMatchingLines
}

public sealed record CoverageDiagnostic(
    string SourceFile,
    CoverageMatchStatus Status,
    IReadOnlyList<string> MatchingCoverageFiles,
    string Message);
