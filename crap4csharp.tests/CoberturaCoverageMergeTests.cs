using Crap4CSharp;

namespace Crap4CSharp.Tests;

public class CoberturaCoverageMergeTests
{
    [Fact]
    public void Read_MergesReportsAndTreatsAnyHitAsCovered()
    {
        using var fixture = SourceFixture.Create("src/Sample.cs", "public class Sample { }");
        using var firstReport = CreateReport("<line number=\"1\" hits=\"0\" /><line number=\"2\" hits=\"0\" />");
        using var secondReport = CreateReport("<line number=\"1\" hits=\"1\" /><line number=\"2\" hits=\"0\" />");
        var projectRoot = Directory.GetParent(Path.GetDirectoryName(fixture.FilePath)!)!.FullName;

        var coverage = new CoberturaCoverageReader().Read([firstReport.FilePath, secondReport.FilePath], projectRoot);

        Assert.Equal(0.5, coverage.GetCoverage(fixture.FilePath, 1, 2));
    }

    [Fact]
    public void Read_RejectsAnEmptyReportList()
    {
        var exception = Assert.Throws<ArgumentException>(() =>
            new CoberturaCoverageReader().Read(Array.Empty<string>()));

        Assert.Contains("At least one Cobertura report", exception.Message);
    }

    private static CoverageReportFixture CreateReport(string lines)
    {
        var directory = Path.Combine(Path.GetTempPath(), "crap4csharp-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var reportPath = Path.Combine(directory, "coverage.cobertura.xml");
        File.WriteAllText(reportPath, $"""
            <coverage>
              <packages><package name="fixture"><classes>
                <class filename="src/Sample.cs" name="Fixture"><lines>{lines}</lines></class>
              </classes></package></packages>
            </coverage>
            """);
        File.SetLastWriteTimeUtc(reportPath, DateTime.UtcNow.AddMinutes(1));
        return new CoverageReportFixture(directory, reportPath);
    }

    private sealed class CoverageReportFixture(string directory, string filePath) : IDisposable
    {
        public string FilePath { get; } = filePath;

        public void Dispose()
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
