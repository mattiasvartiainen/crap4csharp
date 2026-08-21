namespace Crap4CSharp;

public sealed class ChangedSourceSelector
{
    public IReadOnlyList<string> Select(IEnumerable<string> selectedSourceFiles, IEnumerable<string> changedFiles)
    {
        var changedPaths = changedFiles.ToHashSet(PathComparer.Instance);
        var selectedFiles = selectedSourceFiles
            .Where(changedPaths.Contains)
            .Distinct(PathComparer.Instance)
            .OrderBy(path => path, PathComparer.Instance)
            .ToArray();

        return selectedFiles.Length > 0
            ? selectedFiles
            : throw new FileNotFoundException("No changed C# source files matched the selected project, solution, and path filters.");
    }
}
