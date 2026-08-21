using Crap4CSharp;

namespace Crap4CSharp.Tests;

public class AnalysisRootResolverTests
{
    [Fact]
    public void ResolveExplicitFile_ResolvesRelativeProjectPathToItsDirectory()
    {
        var root = CreateTemporaryDirectory();
        var projectPath = Path.Combine(root, "src", "Orders.csproj");
        Directory.CreateDirectory(Path.GetDirectoryName(projectPath)!);
        File.WriteAllText(projectPath, "<Project />");

        try
        {
            var resolved = AnalysisRootResolver.ResolveExplicitFile(root, "src/Orders.csproj", "--project", ".csproj");

            Assert.Equal(Path.GetDirectoryName(projectPath), resolved);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ResolveExplicitFile_RejectsMissingFile()
    {
        var root = CreateTemporaryDirectory();

        try
        {
            var exception = Assert.Throws<ArgumentException>(() =>
                AnalysisRootResolver.ResolveExplicitFile(root, "missing.sln", "--solution", ".sln", ".slnx"));

            Assert.Contains("does not exist", exception.Message);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ResolveExplicitFile_RejectsUnexpectedExtension()
    {
        var root = CreateTemporaryDirectory();
        var filePath = Path.Combine(root, "Orders.txt");
        File.WriteAllText(filePath, "placeholder");

        try
        {
            var exception = Assert.Throws<ArgumentException>(() =>
                AnalysisRootResolver.ResolveExplicitFile(root, filePath, "--project", ".csproj"));

            Assert.Contains("extensions", exception.Message);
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
