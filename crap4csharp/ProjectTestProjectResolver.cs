using System.Diagnostics;
using System.Text.Json;

namespace Crap4CSharp;

public sealed record EvaluatedProjectInfo(
    string ProjectPath,
    bool IsTestProject,
    IReadOnlyList<string> ProjectReferences);

public sealed record InferredTestProject(
    string ProjectPath,
    IReadOnlyList<string> ReferencedSourceProjects);

public interface IEvaluatedProjectReader
{
    EvaluatedProjectInfo Read(string projectPath);
}

public sealed class MsBuildEvaluatedProjectReader : IEvaluatedProjectReader
{
    public EvaluatedProjectInfo Read(string projectPath)
    {
        var fullProjectPath = Path.GetFullPath(projectPath);
        var startInfo = new ProcessStartInfo
        {
            FileName = "dotnet",
            WorkingDirectory = Path.GetDirectoryName(fullProjectPath)!,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add("msbuild");
        startInfo.ArgumentList.Add(fullProjectPath);
        startInfo.ArgumentList.Add("-nologo");
        startInfo.ArgumentList.Add("-getProperty:IsTestProject");
        startInfo.ArgumentList.Add("-getItem:ProjectReference");

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Could not start 'dotnet msbuild' to inspect project references.");
        var outputTask = process.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        var output = outputTask.GetAwaiter().GetResult();
        var error = errorTask.GetAwaiter().GetResult();
        if (process.ExitCode != 0)
        {
            var details = string.IsNullOrWhiteSpace(error) ? output : error;
            throw new InvalidOperationException(
                $"Could not evaluate project '{fullProjectPath}' with 'dotnet msbuild'. Restore the project or specify --test-project explicitly. {TrimDetails(details)}");
        }

        try
        {
            using var document = JsonDocument.Parse(output);
            var root = document.RootElement;
            var isTestProject = root
                .GetProperty("Properties")
                .GetProperty("IsTestProject")
                .GetString()
                ?.Equals("true", StringComparison.OrdinalIgnoreCase) == true;
            var projectDirectory = Path.GetDirectoryName(fullProjectPath)!;
            var references = root
                .GetProperty("Items")
                .GetProperty("ProjectReference")
                .EnumerateArray()
                .Select(item => item.TryGetProperty("FullPath", out var fullPath)
                    ? fullPath.GetString()
                    : item.GetProperty("Identity").GetString())
                .Where(path => !string.IsNullOrWhiteSpace(path))
                .Select(path => Path.GetFullPath(path!, projectDirectory))
                .Distinct(PathComparer.Instance)
                .ToArray();

            return new EvaluatedProjectInfo(fullProjectPath, isTestProject, references);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            throw new InvalidOperationException(
                $"Could not read evaluated project information for '{fullProjectPath}'. Specify --test-project explicitly.",
                exception);
        }
    }

    private static string TrimDetails(string details)
    {
        var normalized = details.Trim();
        return normalized.Length <= 500 ? normalized : normalized[..500] + "...";
    }
}

public sealed class ProjectTestProjectResolver(IEvaluatedProjectReader projectReader)
{
    public IReadOnlyList<InferredTestProject> Resolve(
        IReadOnlyList<ProjectSourceInfo> solutionProjects,
        IReadOnlyList<string> selectedSourceFiles)
    {
        var projectsByPath = new Dictionary<string, EvaluatedProjectInfo>(PathComparer.Instance);
        EvaluatedProjectInfo ReadProject(string projectPath)
        {
            var fullPath = Path.GetFullPath(projectPath);
            if (!projectsByPath.TryGetValue(fullPath, out var project))
            {
                project = projectReader.Read(fullPath);
                projectsByPath.Add(fullPath, project);
            }

            return project;
        }

        var evaluatedProjects = solutionProjects.Select(project => ReadProject(project.ProjectPath)).ToArray();
        var selectedFiles = selectedSourceFiles.ToHashSet(PathComparer.Instance);
        var sourceProjects = solutionProjects
            .Where(project => project.CompileItems.Any(selectedFiles.Contains))
            .Where(project => !ReadProject(project.ProjectPath).IsTestProject)
            .ToArray();
        if (sourceProjects.Length == 0)
        {
            throw new InvalidOperationException(
                "Could not map the selected changed source files to a production project in the solution. Specify --test-project explicitly; no tests were run.");
        }

        var testProjects = evaluatedProjects
            .Where(project => project.IsTestProject)
            .ToArray();
        var sourceProjectPaths = sourceProjects.Select(project => project.ProjectPath).ToHashSet(PathComparer.Instance);
        var matches = new List<InferredTestProject>();

        foreach (var testProject in testProjects)
        {
            var reachedSourceProjects = FindReferencedProjects(testProject.ProjectPath, sourceProjectPaths, ReadProject);
            if (reachedSourceProjects.Count > 0)
            {
                matches.Add(new InferredTestProject(
                    testProject.ProjectPath,
                    reachedSourceProjects
                        .Select(path => sourceProjects.First(project => PathComparer.Instance.Equals(project.ProjectPath, path)).ProjectPath)
                        .OrderBy(path => path, PathComparer.Instance)
                        .ToArray()));
            }
        }

        if (matches.Count == 0)
        {
            var sourceNames = string.Join(", ", sourceProjects.Select(project => Path.GetFileName(project.ProjectPath)));
            throw new InvalidOperationException(
                $"No test project in the selected solution references the changed source project(s): {sourceNames}. Ensure test projects evaluate IsTestProject=true (restore may be required) or specify --test-project explicitly; no tests were run.");
        }

        return matches.OrderBy(match => match.ProjectPath, PathComparer.Instance).ToArray();
    }

    private static HashSet<string> FindReferencedProjects(
        string projectPath,
        HashSet<string> sourceProjectPaths,
        Func<string, EvaluatedProjectInfo> readProject)
    {
        var visited = new HashSet<string>(PathComparer.Instance);
        var reached = new HashSet<string>(PathComparer.Instance);
        var pending = new Stack<string>();
        pending.Push(Path.GetFullPath(projectPath));

        while (pending.TryPop(out var currentPath))
        {
            if (!visited.Add(currentPath))
            {
                continue;
            }

            if (sourceProjectPaths.Contains(currentPath))
            {
                reached.Add(currentPath);
                continue;
            }

            foreach (var reference in readProject(currentPath).ProjectReferences)
            {
                pending.Push(reference);
            }
        }

        return reached;
    }
}
