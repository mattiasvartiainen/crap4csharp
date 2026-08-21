using System.Collections.Concurrent;

namespace Crap4CSharp;

public sealed class CoverageData
{
    private readonly Dictionary<string, List<CoveredLine>> linesByFile;
    private readonly NormalizedKey[] normalizedKeys;
    private readonly ILookup<string, string> keysByFileName;
    private readonly ConcurrentDictionary<string, IReadOnlyList<string>> matchCache = new(StringComparer.Ordinal);

    private CoverageData(Dictionary<string, List<CoveredLine>> linesByFile)
    {
        this.linesByFile = linesByFile;

        // Normalizing coverage keys and grouping them by filename is done once here, rather
        // than on every GetCoverage call, since a large Cobertura report combined with a
        // large method count would otherwise repeat the same normalization work O(methods)
        // times per coverage entry.
        normalizedKeys = linesByFile.Keys
            .Select(key => new NormalizedKey(key, key.Replace('\\', '/').TrimStart('/')))
            .ToArray();
        keysByFileName = normalizedKeys.ToLookup(
            entry => Path.GetFileName(entry.Normalized),
            entry => entry.Original,
            StringComparer.OrdinalIgnoreCase);
    }

    public static CoverageData Load(string path) => new CoberturaCoverageReader().Read(path);

    internal static CoverageData Create(Dictionary<string, List<CoveredLine>> linesByFile) => new(linesByFile);

    public double? GetCoverage(string sourceFile, int startLine, int endLine)
    {
        var matchingKeys = GetMatchingKeys(sourceFile);
        var matching = matchingKeys
            .SelectMany(key => linesByFile[key])
            .Where(line => line.Number >= startLine && line.Number <= endLine)
            .GroupBy(line => line.Number)
            .Select(group => group.Any(line => line.Hit))
            .ToArray();

        return matching.Length == 0 ? null : matching.Count(hit => hit) / (double)matching.Length;
    }

    private IReadOnlyList<string> GetMatchingKeys(string sourceFile)
    {
        // Analyze() calls GetCoverage once per method, so the same source file is looked up
        // repeatedly. Cache the resolved coverage keys per file instead of recomputing them
        // for every method.
        return matchCache.GetOrAdd(sourceFile, FindMatchingKeys);
    }

    private IReadOnlyList<string> FindMatchingKeys(string sourceFile)
    {
        var normalizedSource = Path.GetFullPath(sourceFile).Replace('\\', '/');

        var suffixMatches = normalizedKeys
            .Where(entry => MatchesSuffix(entry.Normalized, normalizedSource))
            .Select(entry => entry.Original)
            .ToArray();
        if (suffixMatches.Length > 0)
        {
            return suffixMatches;
        }

        // Falling back to a filename-only match is only safe when it is unambiguous. Two
        // files with the same name in different folders (for example, two Constants.cs
        // files) must not be silently attributed to the wrong file's coverage lines.
        var filenameMatches = keysByFileName[Path.GetFileName(normalizedSource)].ToArray();
        return filenameMatches.Length == 1 ? filenameMatches : [];
    }

    private static bool MatchesSuffix(string normalizedCoverage, string normalizedSource) =>
        normalizedSource.EndsWith('/' + normalizedCoverage, StringComparison.OrdinalIgnoreCase);

    private readonly record struct NormalizedKey(string Original, string Normalized);

    internal sealed record CoveredLine(int Number, bool Hit);
}
