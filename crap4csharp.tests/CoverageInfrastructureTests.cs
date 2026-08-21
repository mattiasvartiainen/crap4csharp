using Crap4CSharp;

namespace Crap4CSharp.Tests;

public class CoverageInfrastructureTests
{
    [Fact]
    public void CoberturaCoverageReader_ReadsCoverageWithoutRunningTests()
    {
        using var fixture = SourceFixture.Create("src/Sample.cs", "public class Sample { }");
        using var coverage = CoberturaFixture.Create(fixture.FilePath, """
            <line number="1" hits="1" />
            <line number="2" hits="0" />
            <line number="3" hits="1" />
            """);

        var data = new CoberturaCoverageReader().Read(coverage.FilePath);

        Assert.Equal(2d / 3d, data.GetCoverage(fixture.FilePath, 1, 3));
    }

    [Fact]
    public void CoberturaCoverageReader_SupportsNamespacesAndWindowsSeparators()
    {
        using var fixture = SourceFixture.Create("src/Sample.cs", "public class Sample { }");
        var projectRoot = Directory.GetParent(Path.GetDirectoryName(fixture.FilePath)!)!.FullName;
        var reportPath = CreateCoverageReport("""
            <?xml version="1.0" encoding="utf-8"?>
            <coverage xmlns="http://cobertura.sourceforge.net/xml/coverage">
              <packages>
                <package name="fixture">
                  <classes>
                    <class filename="src\Sample.cs" name="Fixture">
                      <lines>
                        <line number="1" hits="1" />
                        <line number="2" hits="0" />
                        <line number="3" hits="1" />
                      </lines>
                    </class>
                  </classes>
                </package>
              </packages>
            </coverage>
            """);
        try
        {
            var data = new CoberturaCoverageReader().Read(reportPath, projectRoot);

            Assert.Equal(2d / 3d, data.GetCoverage(fixture.FilePath, 1, 3));
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(reportPath)!, recursive: true);
        }
    }

    [Fact]
    public void CoberturaCoverageReader_ResolvesRelativePathsFromReportDirectory()
    {
        using var fixture = SourceFixture.Create("src/Sample.cs", "public class Sample { }");
        var projectRoot = Directory.GetParent(Path.GetDirectoryName(fixture.FilePath)!)!.FullName;
        var reportDirectory = Path.Combine(projectRoot, "TestResults");
        Directory.CreateDirectory(reportDirectory);
        var reportPath = Path.Combine(reportDirectory, "coverage.cobertura.xml");
        File.WriteAllText(reportPath, """
            <coverage>
              <packages>
                <package name="fixture">
                  <classes>
                    <class filename="../src/Sample.cs" name="Fixture">
                      <lines><line number="1" hits="1" /></lines>
                    </class>
                  </classes>
                </package>
              </packages>
            </coverage>
            """);
        try
        {
            var data = new CoberturaCoverageReader().Read(reportPath);

            Assert.Equal(1d, data.GetCoverage(fixture.FilePath, 1, 1));
        }
        finally
        {
            Directory.Delete(reportDirectory, recursive: true);
        }
    }

    [Fact]
    public void CoberturaCoverageReader_DeduplicatesLinesAndKeepsAnyHit()
    {
        using var fixture = SourceFixture.Create("src/Sample.cs", "public class Sample { }");
        var reportPath = CreateCoverageReport($"""
            <coverage>
              <packages>
                <package name="fixture">
                  <classes>
                    <class filename="{Path.GetRelativePath(Directory.GetCurrentDirectory(), fixture.FilePath).Replace('\\', '/')}" name="First">
                      <lines>
                        <line number="1" hits="0" />
                        <line number="2" hits="0" />
                      </lines>
                    </class>
                    <class filename="{Path.GetRelativePath(Directory.GetCurrentDirectory(), fixture.FilePath).Replace('\\', '/')}" name="Second">
                      <lines>
                        <line number="1" hits="1" />
                      </lines>
                    </class>
                  </classes>
                </package>
              </packages>
            </coverage>
            """);
        try
        {
            var data = new CoberturaCoverageReader().Read(reportPath);

            Assert.Equal(0.5, data.GetCoverage(fixture.FilePath, 1, 2));
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(reportPath)!, recursive: true);
        }
    }

    private static string CreateCoverageReport(string xml)
    {
        var directory = Path.Combine(Path.GetTempPath(), "crap4csharp-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "coverage.cobertura.xml");
        File.WriteAllText(path, xml);
        return path;
    }

    [Fact]
    public async Task DotnetTestRunner_CompletesForSuccessfulCommand()
    {
        await new DotnetTestRunner().RunAsync(Directory.GetCurrentDirectory(), "exit 0");
    }

    [Fact]
    public async Task DotnetTestRunner_ThrowsWhenCommandFails()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new DotnetTestRunner().RunAsync(Directory.GetCurrentDirectory(), "exit 7"));

        Assert.Contains("exit code 7", exception.Message);
    }
}
