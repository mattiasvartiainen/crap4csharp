using System.Xml.Linq;

namespace Crap4CSharp;

public interface ICoverageReader
{
    CoverageData Read(string path, string? projectRoot = null);
}

public sealed class CoberturaCoverageReader : ICoverageReader
{
    public CoverageData Read(string path, string? projectRoot = null) => Read([path], projectRoot);

    public CoverageData Read(IEnumerable<string> paths, string? projectRoot = null)
    {
        var reportPaths = paths.Select(Path.GetFullPath).Distinct(PathComparer.Instance).ToArray();
        if (reportPaths.Length == 0)
        {
            throw new ArgumentException("At least one Cobertura report path is required.", nameof(paths));
        }

        var linesByFile = new Dictionary<string, Dictionary<int, bool>>(StringComparer.OrdinalIgnoreCase);
        foreach (var reportPath in reportPaths)
        {
            var document = XDocument.Load(reportPath);
            var reportDirectory = Path.GetDirectoryName(reportPath);
            foreach (var classElement in document.Descendants().Where(element => element.Name.LocalName == "class"))
            {
                var file = classElement.Attribute("filename")?.Value;
                if (string.IsNullOrWhiteSpace(file))
                {
                    continue;
                }

                foreach (var key in ResolveFileKeys(file, reportDirectory, projectRoot))
                {
                    if (!linesByFile.TryGetValue(key, out var lines))
                    {
                        lines = new Dictionary<int, bool>();
                        linesByFile[key] = lines;
                    }

                    foreach (var lineElement in classElement.Descendants().Where(element => element.Name.LocalName == "line"))
                    {
                        if (!int.TryParse(lineElement.Attribute("number")?.Value, out var number))
                        {
                            continue;
                        }

                        var hits = int.TryParse(lineElement.Attribute("hits")?.Value, out var value) ? value : 0;
                        lines[number] = lines.TryGetValue(number, out var previouslyCovered)
                            ? previouslyCovered || hits > 0
                            : hits > 0;
                    }
                }
            }
        }

        var normalizedLines = linesByFile.ToDictionary(
            entry => entry.Key,
            entry => entry.Value
                .Select(line => new CoverageData.CoveredLine(line.Key, line.Value))
                .ToList(),
            StringComparer.OrdinalIgnoreCase);
        return CoverageData.Create(normalizedLines, projectRoot: projectRoot);
    }

    private static IReadOnlyList<string> ResolveFileKeys(string file, string? reportDirectory, string? projectRoot)
    {
        if (Path.IsPathRooted(file) || IsWindowsAbsolutePath(file))
        {
            return [Path.IsPathRooted(file) ? Path.GetFullPath(file) : file];
        }

        var normalized = file.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (reportDirectory is not null)
        {
            keys.Add(Path.GetFullPath(normalized, reportDirectory));
        }

        if (projectRoot is not null)
        {
            keys.Add(Path.GetFullPath(normalized, projectRoot));
        }

        return keys.Count > 0 ? keys.ToArray() : [file];
    }

    private static bool IsWindowsAbsolutePath(string path) =>
        path.Length >= 3 && char.IsLetter(path[0]) && path[1] == ':' && path[2] is '/' or '\\';
}
