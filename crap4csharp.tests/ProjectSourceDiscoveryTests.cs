using Crap4CSharp;

namespace Crap4CSharp.Tests;

public class ProjectSourceDiscoveryTests
{
    [Fact]
    public void ProjectFileReader_ResolvesDefaultCompileItemsAndBuildOutputExclusions()
    {
        var root = CreateTemporaryDirectory();
        var projectPath = Path.Combine(root, "Orders.csproj");
        var sourcePath = Path.Combine(root, "Orders.cs");
        var generatedPath = Path.Combine(root, "Generated", "Generated.cs");
        var buildPath = Path.Combine(root, "obj", "Generated.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(generatedPath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(buildPath)!);
        File.WriteAllText(projectPath, "<Project Sdk=\"Microsoft.NET.Sdk\" />");
        File.WriteAllText(sourcePath, "public class Orders { }");
        File.WriteAllText(generatedPath, "public class Generated { }");
        File.WriteAllText(buildPath, "public class BuildGenerated { }");

        try
        {
            var project = new ProjectFileReader().Read(projectPath);

            Assert.Equal(Path.GetFullPath(projectPath), project.ProjectPath);
            Assert.Equal(Path.GetFullPath(root), project.ProjectDirectory);
            Assert.Contains(Path.GetFullPath(sourcePath), project.CompileItems);
            Assert.Contains(Path.GetFullPath(generatedPath), project.CompileItems);
            Assert.DoesNotContain(Path.GetFullPath(buildPath), project.CompileItems);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ProjectFileReader_AppliesCompileIncludeAndExcludePatterns()
    {
        var root = CreateTemporaryDirectory();
        var projectPath = Path.Combine(root, "Orders.csproj");
        var includedPath = Path.Combine(root, "src", "Included.cs");
        var excludedPath = Path.Combine(root, "src", "Excluded.cs");
        var outsidePath = Path.Combine(root, "Outside.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(includedPath)!);
        File.WriteAllText(projectPath, """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
              </PropertyGroup>
              <ItemGroup>
                <Compile Include="src/**/*.cs" Exclude="src/Excluded.cs" />
              </ItemGroup>
            </Project>
            """);
        File.WriteAllText(includedPath, "public class Included { }");
        File.WriteAllText(excludedPath, "public class Excluded { }");
        File.WriteAllText(outsidePath, "public class Outside { }");

        try
        {
            var project = new ProjectFileReader().Read(projectPath);

            Assert.Contains(Path.GetFullPath(includedPath), project.CompileItems);
            Assert.DoesNotContain(Path.GetFullPath(excludedPath), project.CompileItems);
            Assert.DoesNotContain(Path.GetFullPath(outsidePath), project.CompileItems);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void SolutionProjectReader_ReadsProjectsFromSlnx()
    {
        var root = CreateTemporaryDirectory();
        var firstProject = Path.Combine(root, "src", "First", "First.csproj");
        var secondProject = Path.Combine(root, "src", "Second", "Second.csproj");
        var solutionPath = Path.Combine(root, "Company.slnx");
        Directory.CreateDirectory(Path.GetDirectoryName(firstProject)!);
        Directory.CreateDirectory(Path.GetDirectoryName(secondProject)!);
        File.WriteAllText(firstProject, "<Project Sdk=\"Microsoft.NET.Sdk\" />");
        File.WriteAllText(secondProject, "<Project Sdk=\"Microsoft.NET.Sdk\" />");
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(firstProject)!, "First.cs"), "public class First { }");
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(secondProject)!, "Second.cs"), "public class Second { }");
        File.WriteAllText(solutionPath, """
            <Solution>
              <Project Path="src/First/First.csproj" />
              <Project Path="src/Second/Second.csproj" />
            </Solution>
            """);

        try
        {
            var projects = new SolutionProjectReader().Read(solutionPath);

            Assert.Equal(2, projects.Count);
            Assert.Contains(projects, project => project.ProjectPath.Equals(Path.GetFullPath(firstProject), StringComparison.OrdinalIgnoreCase));
            Assert.Contains(projects, project => project.ProjectPath.Equals(Path.GetFullPath(secondProject), StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "crap4csharp-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
