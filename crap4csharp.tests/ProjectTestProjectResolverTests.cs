using Crap4CSharp;

namespace Crap4CSharp.Tests;

public class ProjectTestProjectResolverTests
{
    [Fact]
    public void Resolve_SelectsTestProjectsThatTransitivelyReferenceChangedOwners()
    {
        using var fixture = DirectoryFixture.Create();
        var productionPath = CreateProject(fixture.Path, "Production.csproj");
        var helperPath = CreateProject(fixture.Path, "Helper.csproj");
        var testPath = CreateProject(fixture.Path, "Production.Tests.csproj");
        var unrelatedPath = CreateProject(fixture.Path, "Unrelated.Tests.csproj");
        var sourcePath = Path.Combine(fixture.Path, "Production.cs");
        File.WriteAllText(sourcePath, "public class Production { }");
        var projects = new[]
        {
            new ProjectSourceInfo(productionPath, fixture.Path, [sourcePath]),
            new ProjectSourceInfo(helperPath, fixture.Path, []),
            new ProjectSourceInfo(testPath, fixture.Path, []),
            new ProjectSourceInfo(unrelatedPath, fixture.Path, [])
        };
        var reader = new StubEvaluatedProjectReader(
        [
            new EvaluatedProjectInfo(productionPath, false, []),
            new EvaluatedProjectInfo(helperPath, false, [productionPath]),
            new EvaluatedProjectInfo(testPath, true, [helperPath]),
            new EvaluatedProjectInfo(unrelatedPath, true, [])
        ]);

        var result = new ProjectTestProjectResolver(reader).Resolve(projects, [sourcePath]);

        var inferred = Assert.Single(result);
        Assert.Equal(testPath, inferred.ProjectPath);
        Assert.Equal([productionPath], inferred.ReferencedSourceProjects);
    }

    [Fact]
    public void Resolve_ThrowsWhenChangedFilesHaveNoOwningProject()
    {
        using var fixture = DirectoryFixture.Create();
        var projectPath = CreateProject(fixture.Path, "Production.csproj");
        var selectedSource = Path.Combine(fixture.Path, "Outside.cs");
        var projects = new[] { new ProjectSourceInfo(projectPath, fixture.Path, []) };
        var reader = new StubEvaluatedProjectReader([new EvaluatedProjectInfo(projectPath, false, [])]);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            new ProjectTestProjectResolver(reader).Resolve(projects, [selectedSource]));

        Assert.Contains("Could not map", exception.Message);
        Assert.Contains("no tests were run", exception.Message);
    }

    [Fact]
    public void Resolve_ThrowsInsteadOfReturningNoProjectsWhenGraphHasNoMatch()
    {
        using var fixture = DirectoryFixture.Create();
        var productionPath = CreateProject(fixture.Path, "Production.csproj");
        var testPath = CreateProject(fixture.Path, "Other.Tests.csproj");
        var sourcePath = Path.Combine(fixture.Path, "Production.cs");
        File.WriteAllText(sourcePath, "public class Production { }");
        var projects = new[]
        {
            new ProjectSourceInfo(productionPath, fixture.Path, [sourcePath]),
            new ProjectSourceInfo(testPath, fixture.Path, [])
        };
        var reader = new StubEvaluatedProjectReader(
        [
            new EvaluatedProjectInfo(productionPath, false, []),
            new EvaluatedProjectInfo(testPath, true, [])
        ]);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            new ProjectTestProjectResolver(reader).Resolve(projects, [sourcePath]));

        Assert.Contains("No test project", exception.Message);
        Assert.Contains("restore may be required", exception.Message);
        Assert.Contains("no tests were run", exception.Message);
    }

    private static string CreateProject(string root, string name)
    {
        var path = Path.Combine(root, name);
        File.WriteAllText(path, "<Project />");
        return path;
    }

    private sealed class StubEvaluatedProjectReader(IEnumerable<EvaluatedProjectInfo> projects) : IEvaluatedProjectReader
    {
        private readonly Dictionary<string, EvaluatedProjectInfo> projectsByPath =
            projects.ToDictionary(project => project.ProjectPath, StringComparer.OrdinalIgnoreCase);

        public EvaluatedProjectInfo Read(string projectPath) => projectsByPath[Path.GetFullPath(projectPath)];
    }
}
