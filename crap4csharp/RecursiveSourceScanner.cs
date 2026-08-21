namespace Crap4CSharp;

public sealed class RecursiveSourceScanner
{
    public IReadOnlyList<string> Find(
        string root,
        IReadOnlyList<string> pathFilters,
        AnalysisConfiguration? configuration = null)
    {
        var candidates = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories);
        return new SourceFileSelector().Select(
            candidates,
            root,
            pathFilters,
            configuration ?? AnalysisConfiguration.Load(root, null, root));
    }

    internal static bool IsExcluded(string path) => SourceExclusions.IsExcluded(path);
}
