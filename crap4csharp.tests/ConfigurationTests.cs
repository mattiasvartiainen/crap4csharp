using Crap4CSharp;

namespace Crap4CSharp.Tests;

public class ConfigurationTests
{
    [Fact]
    public void Load_ReadsAutomaticConfigAndUsesSourceRootsAsIncludeAlias()
    {
        var root = CreateTemporaryDirectory();
        File.WriteAllText(Path.Combine(root, AnalysisConfiguration.DefaultFileName), """
            {
              "sourceRoots": ["src"],
              "exclude": ["**/Generated/**"]
            }
            """);

        try
        {
            var configuration = AnalysisConfiguration.Load(root, null, root);

            Assert.Equal(["src"], configuration.IncludePatterns);
            Assert.Equal(["**/Generated/**"], configuration.ExcludePatterns);
            Assert.Equal(Path.Combine(root, AnalysisConfiguration.DefaultFileName), configuration.FilePath);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void SourceFileSelector_AppliesConfiguredIncludeAndExcludeGlobs()
    {
        var root = CreateTemporaryDirectory();
        var included = Path.Combine(root, "src", "Included.cs");
        var generated = Path.Combine(root, "src", "Generated", "Generated.cs");
        var outside = Path.Combine(root, "other", "Other.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(included)!);
        Directory.CreateDirectory(Path.GetDirectoryName(generated)!);
        Directory.CreateDirectory(Path.GetDirectoryName(outside)!);
        File.WriteAllText(included, "public class Included { }");
        File.WriteAllText(generated, "public class Generated { }");
        File.WriteAllText(outside, "public class Other { }");
        File.WriteAllText(Path.Combine(root, AnalysisConfiguration.DefaultFileName), """
            {
              "include": ["src/**/*.cs"],
              "exclude": ["**/Generated/**"]
            }
            """);

        try
        {
            var configuration = AnalysisConfiguration.Load(root, null, root);
            var files = new SourceFileSelector().Select(
                Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories),
                root,
                [],
                configuration);

            var file = Assert.Single(files);
            Assert.Equal(Path.GetFullPath(included), file);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void SourceFileSelector_CommandLineFiltersOverrideConfiguredIncludes()
    {
        var root = CreateTemporaryDirectory();
        var included = Path.Combine(root, "src", "Included.cs");
        var other = Path.Combine(root, "other", "Other.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(included)!);
        Directory.CreateDirectory(Path.GetDirectoryName(other)!);
        File.WriteAllText(included, "public class Included { }");
        File.WriteAllText(other, "public class Other { }");
        File.WriteAllText(Path.Combine(root, AnalysisConfiguration.DefaultFileName), """
            {
              "include": ["src/**/*.cs"]
            }
            """);

        try
        {
            var configuration = AnalysisConfiguration.Load(root, null, root);
            var files = new SourceFileSelector().Select(
                Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories),
                root,
                ["other/"],
                configuration);

            var file = Assert.Single(files);
            Assert.Equal(Path.GetFullPath(other), file);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Load_ThrowsForMissingExplicitConfig()
    {
        var root = CreateTemporaryDirectory();

        try
        {
            var exception = Assert.Throws<FileNotFoundException>(() =>
                AnalysisConfiguration.Load(root, "missing.json", root));

            Assert.Contains("missing.json", exception.Message);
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
