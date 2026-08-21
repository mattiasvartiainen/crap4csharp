using Crap4CSharp;

namespace Crap4CSharp.Tests;

public class CoverageFileLocatorTests
{
    [Fact]
    public void PrepareDefaultResultsDirectory_RemovesPreviousCoverage()
    {
        using var fixture = DirectoryFixture.Create();
        var staleDirectory = Path.Combine(fixture.Path, CoverageFileLocator.DefaultResultsDirectoryName);
        Directory.CreateDirectory(staleDirectory);
        var staleFile = Path.Combine(staleDirectory, "coverage.cobertura.xml");
        File.WriteAllText(staleFile, "stale");

        var resultsDirectory = CoverageFileLocator.PrepareDefaultResultsDirectory(fixture.Path);

        Assert.Equal(staleDirectory, resultsDirectory);
        Assert.False(File.Exists(staleFile));
        Assert.True(Directory.Exists(resultsDirectory));
    }

    [Fact]
    public void FindFreshCoverageFile_IgnoresOlderReports()
    {
        using var fixture = DirectoryFixture.Create();
        var reportsDirectory = Path.Combine(fixture.Path, "reports");
        Directory.CreateDirectory(reportsDirectory);
        var staleFile = Path.Combine(reportsDirectory, "coverage.cobertura.xml");
        File.WriteAllText(staleFile, "stale");
        File.SetLastWriteTimeUtc(staleFile, DateTime.UtcNow.AddHours(-1));

        Assert.Throws<FileNotFoundException>(() =>
            CoverageFileLocator.FindFreshCoverageFile(fixture.Path, DateTime.UtcNow.AddMinutes(-1)));
    }

    [Fact]
    public void FindFreshCoverageFiles_ReturnsEveryFreshReport()
    {
        using var fixture = DirectoryFixture.Create();
        var firstReport = Path.Combine(fixture.Path, "first", "coverage.cobertura.xml");
        var secondReport = Path.Combine(fixture.Path, "second", "coverage.cobertura.xml");
        Directory.CreateDirectory(Path.GetDirectoryName(firstReport)!);
        Directory.CreateDirectory(Path.GetDirectoryName(secondReport)!);
        File.WriteAllText(firstReport, "first");
        File.WriteAllText(secondReport, "second");
        var startedAtUtc = DateTime.UtcNow;
        File.SetLastWriteTimeUtc(firstReport, startedAtUtc.AddSeconds(1));
        File.SetLastWriteTimeUtc(secondReport, startedAtUtc.AddSeconds(2));

        var reports = CoverageFileLocator.FindFreshCoverageFiles(fixture.Path, startedAtUtc);

        Assert.Equal(2, reports.Count);
        Assert.Contains(firstReport, reports);
        Assert.Contains(secondReport, reports);
    }
}

internal sealed class DirectoryFixture : IDisposable
{
    private DirectoryFixture(string path) => Path = path;

    public string Path { get; }

    public static DirectoryFixture Create()
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "crap4csharp-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return new DirectoryFixture(path);
    }

    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
