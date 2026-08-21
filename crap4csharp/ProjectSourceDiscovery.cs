using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Crap4CSharp;

public sealed record ProjectSourceInfo(
    string ProjectPath,
    string ProjectDirectory,
    IReadOnlyList<string> CompileItems);

public sealed class ProjectFileReader
{
    public ProjectSourceInfo Read(string projectPath)
    {
        var fullProjectPath = Path.GetFullPath(projectPath);
        if (!File.Exists(fullProjectPath))
        {
            throw new FileNotFoundException($"Project file was not found: {projectPath}", fullProjectPath);
        }

        var projectDirectory = Path.GetDirectoryName(fullProjectPath)!;
        var document = XDocument.Load(fullProjectPath);
        var enableDefaultCompileItems = !document
            .Descendants()
            .Where(element => element.Name.LocalName == "EnableDefaultCompileItems")
            .Any(element => string.Equals(element.Value.Trim(), "false", StringComparison.OrdinalIgnoreCase));

        var compileItems = enableDefaultCompileItems
            ? EnumerateDefaultCompileItems(projectDirectory).ToHashSet(PathComparer.Instance)
            : new HashSet<string>(PathComparer.Instance);

        foreach (var item in document.Descendants().Where(element => element.Name.LocalName == "Compile"))
        {
            AddPatterns(compileItems, projectDirectory, item.Attribute("Include")?.Value);
            RemovePatterns(compileItems, projectDirectory, item.Attribute("Remove")?.Value);
            RemovePatterns(compileItems, projectDirectory, item.Attribute("Exclude")?.Value);
        }

        return new ProjectSourceInfo(
            fullProjectPath,
            projectDirectory,
            compileItems.OrderBy(path => path, PathComparer.Instance).ToArray());
    }

    private static IEnumerable<string> EnumerateDefaultCompileItems(string projectDirectory)
    {
        return Directory.EnumerateFiles(projectDirectory, "*.cs", SearchOption.AllDirectories)
            .Where(path => !SourceExclusions.IsBuildOutput(path));
    }

    private static void AddPatterns(HashSet<string> compileItems, string projectDirectory, string? patterns)
    {
        foreach (var pattern in SplitPatterns(patterns))
        {
            foreach (var file in ExpandPattern(projectDirectory, pattern))
            {
                compileItems.Add(file);
            }
        }
    }

    private static void RemovePatterns(HashSet<string> compileItems, string projectDirectory, string? patterns)
    {
        foreach (var pattern in SplitPatterns(patterns))
        {
            foreach (var file in ExpandPattern(projectDirectory, pattern))
            {
                compileItems.Remove(file);
            }
        }
    }

    private static IEnumerable<string> SplitPatterns(string? patterns)
    {
        return string.IsNullOrWhiteSpace(patterns)
            ? []
            : patterns.Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static IEnumerable<string> ExpandPattern(string projectDirectory, string pattern)
    {
        var normalizedPattern = pattern.Replace('\\', '/');
        var fullPattern = Path.GetFullPath(pattern.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar), projectDirectory);
        if (!GlobMatcher.ContainsWildcard(fullPattern))
        {
            return File.Exists(fullPattern) ? [fullPattern] : [];
        }

        var relativePattern = normalizedPattern.TrimStart('.', '/');
        var regex = GlobMatcher.ToRegex(relativePattern);
        return Directory.EnumerateFiles(projectDirectory, "*.cs", SearchOption.AllDirectories)
            .Where(path => !SourceExclusions.IsBuildOutput(path))
            .Where(path => regex.IsMatch(Path.GetRelativePath(projectDirectory, path).Replace('\\', '/')));
    }
}

public sealed class SolutionProjectReader(ProjectFileReader? projectFileReader = null)
{
    private static readonly Regex ClassicSolutionProject = new(
        "^Project\\(.*?\\)\\s*=\\s*\".*?\",\\s*\"(?<path>[^\"]+\\.(?:csproj|fsproj|vbproj))\"",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private readonly ProjectFileReader _projectFileReader = projectFileReader ?? new ProjectFileReader();

    public IReadOnlyList<ProjectSourceInfo> Read(string solutionPath)
    {
        var fullSolutionPath = Path.GetFullPath(solutionPath);
        if (!File.Exists(fullSolutionPath))
        {
            throw new FileNotFoundException($"Solution file was not found: {solutionPath}", fullSolutionPath);
        }

        var solutionDirectory = Path.GetDirectoryName(fullSolutionPath)!;
        var projectPaths = Path.GetExtension(fullSolutionPath).Equals(".slnx", StringComparison.OrdinalIgnoreCase)
            ? ReadSlnxProjectPaths(fullSolutionPath)
            : ReadClassicSolutionProjectPaths(fullSolutionPath);

        return projectPaths
            .Select(path => Path.GetFullPath(path, solutionDirectory))
            .Where(path => Path.GetExtension(path).Equals(".csproj", StringComparison.OrdinalIgnoreCase))
            .Distinct(PathComparer.Instance)
            .Select(_projectFileReader.Read)
            .ToArray();
    }

    private static IEnumerable<string> ReadSlnxProjectPaths(string solutionPath)
    {
        var document = XDocument.Load(solutionPath);
        return document
            .Descendants()
            .Where(element => element.Name.LocalName == "Project")
            .Select(element => element.Attribute("Path")?.Value)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => path!);
    }

    private static IEnumerable<string> ReadClassicSolutionProjectPaths(string solutionPath)
    {
        return File.ReadLines(solutionPath)
            .Select(line => ClassicSolutionProject.Match(line))
            .Where(match => match.Success)
            .Select(match => match.Groups["path"].Value.Replace('\\', Path.DirectorySeparatorChar));
    }
}

internal sealed class PathComparer : IEqualityComparer<string>, IComparer<string>
{
    public static PathComparer Instance { get; } = new();

    public bool Equals(string? x, string? y) => string.Equals(x, y, StringComparison.OrdinalIgnoreCase);

    public int GetHashCode(string obj) => StringComparer.OrdinalIgnoreCase.GetHashCode(obj);

    public int Compare(string? x, string? y) => StringComparer.OrdinalIgnoreCase.Compare(x, y);
}
