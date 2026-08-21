using Crap4CSharp;

namespace Crap4CSharp.Tests;

public class RecursiveSourceScannerTests
{
    [Fact]
    public void Find_UsesRecursiveFallbackAndExcludesGeneratedAndBuildFiles()
    {
        var root = CreateTemporaryDirectory();
        var included = Path.Combine(root, "src", "Included.cs");
        var testFile = Path.Combine(root, "tests", "Excluded.cs");
        var buildFile = Path.Combine(root, "bin", "Excluded.cs");
        var generatedFile = Path.Combine(root, "src", "Generated.g.cs");
        var designerFile = Path.Combine(root, "src", "Form.designer.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(included)!);
        Directory.CreateDirectory(Path.GetDirectoryName(testFile)!);
        Directory.CreateDirectory(Path.GetDirectoryName(buildFile)!);
        File.WriteAllText(included, "public class Included { }");
        File.WriteAllText(testFile, "public class Excluded { }");
        File.WriteAllText(buildFile, "public class Excluded { }");
        File.WriteAllText(generatedFile, "public class Generated { }");
        File.WriteAllText(designerFile, "public class Designer { }");

        try
        {
            var files = new RecursiveSourceScanner().Find(root, []);

            var file = Assert.Single(files);
            Assert.Equal(Path.GetFullPath(included), file);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Find_AppliesPathFiltersToFallbackFiles()
    {
        var root = CreateTemporaryDirectory();
        var included = Path.Combine(root, "src", "Included.cs");
        var other = Path.Combine(root, "other", "Other.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(included)!);
        Directory.CreateDirectory(Path.GetDirectoryName(other)!);
        File.WriteAllText(included, "public class Included { }");
        File.WriteAllText(other, "public class Other { }");

        try
        {
            var files = new RecursiveSourceScanner().Find(root, ["src/"]);

            var file = Assert.Single(files);
            Assert.Equal(Path.GetFullPath(included), file);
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
