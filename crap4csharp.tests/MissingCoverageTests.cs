using Crap4CSharp;

namespace Crap4CSharp.Tests;

public class MissingCoverageTests
{
    [Fact]
    public void CoverageData_ReturnsZeroForAnUnmatchedSourceFile()
    {
        using var fixture = SourceFixture.Create("src/Sample.cs", "public class Sample { }");
        using var coverage = CoberturaFixture.Create(fixture.FilePath, "<line number=\"1\" hits=\"1\" />");
        var unmatchedSource = Path.Combine(Path.GetDirectoryName(fixture.FilePath)!, "Different.cs");

        var data = new CoberturaCoverageReader().Read(coverage.FilePath);
        var diagnostic = data.ExplainCoverage(unmatchedSource, 1, 10);
        var result = data.GetCoverage(unmatchedSource, 1, 10);

        Assert.Null(result);
        Assert.Equal(CoverageMatchStatus.NoMatchingFile, diagnostic.Status);
    }

    [Fact]
    public void CoverageData_ReturnsZeroForAnUnmatchedLineRange()
    {
        using var fixture = SourceFixture.Create("src/Sample.cs", "public class Sample { }");
        using var coverage = CoberturaFixture.Create(fixture.FilePath, "<line number=\"1\" hits=\"1\" />");

        var result = new CoberturaCoverageReader().Read(coverage.FilePath).GetCoverage(fixture.FilePath, 10, 20);

        Assert.Null(result);
    }

    [Fact]
    public void CoverageData_ReturnsZeroWhenTheReportHasNoLineEntries()
    {
        using var fixture = SourceFixture.Create("src/Sample.cs", "public class Sample { }");
        using var coverage = CoberturaFixture.Create(fixture.FilePath, string.Empty);

        var result = new CoberturaCoverageReader().Read(coverage.FilePath).GetCoverage(fixture.FilePath, 1, 10);

        Assert.Null(result);
    }

    [Fact]
    public void CoverageData_DoesNotGuessWhenMultipleFilesShareTheSameName()
    {
        using var fixture = SourceFixture.Create("src/Constants.cs", "public class Constants { }");
        var directory = Path.Combine(Path.GetTempPath(), "crap4csharp-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var coveragePath = Path.Combine(directory, "coverage.cobertura.xml");
        try
        {
            // Neither coverage entry shares a path suffix with the queried source file, but
            // both share its filename. Picking either one would silently attribute the wrong
            // class's coverage lines, so the result must be unknown (null) instead.
            var xml = """
                <?xml version="1.0" encoding="utf-8"?>
                <coverage>
                  <packages>
                    <package name="fixture">
                      <classes>
                        <class filename="ModuleA/Constants.cs" name="ModuleA.Constants">
                          <lines>
                            <line number="1" hits="1" />
                          </lines>
                        </class>
                        <class filename="ModuleB/Constants.cs" name="ModuleB.Constants">
                          <lines>
                            <line number="1" hits="0" />
                          </lines>
                        </class>
                      </classes>
                    </package>
                  </packages>
                </coverage>
                """;
            File.WriteAllText(coveragePath, xml);

            var data = new CoberturaCoverageReader().Read(coveragePath);
            var diagnostic = data.ExplainCoverage(fixture.FilePath, 1, 10);
            Assert.Equal(CoverageMatchStatus.AmbiguousFile, diagnostic.Status);
            Assert.Contains("multiple possible files", diagnostic.Message);
            var result = data.GetCoverage(fixture.FilePath, 1, 10);

            Assert.Null(result);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void CoverageData_SupportsConcurrentCoverageLookups()
    {
        using var fixture = SourceFixture.Create("src/Sample.cs", "public class Sample { }");
        using var coverage = CoberturaFixture.Create(fixture.FilePath, """
            <line number="1" hits="1" />
            <line number="2" hits="0" />
            <line number="3" hits="1" />
            """);
        var data = new CoberturaCoverageReader().Read(coverage.FilePath);
        var results = new double?[100];

        Parallel.For(0, results.Length, index =>
        {
            results[index] = data.GetCoverage(fixture.FilePath, 1, 3);
        });

        Assert.All(results, result => Assert.Equal(2d / 3d, result));
    }

    [Fact]
    public void Analyze_UsesWorstCaseScoreWhenCoverageIsMissing()
    {
        using var fixture = SourceFixture.Create("src/Sample.cs", """
            public static class Sample
            {
                public static int Calculate(bool condition)
                {
                    if (condition)
                    {
                        return 1;
                    }

                    return 0;
                }
            }
            """);

        var metric = Assert.Single(new CSharpAnalyzer().Analyze([fixture.FilePath], coverage: null));

        Assert.Equal(2, metric.Complexity);
        Assert.Null(metric.Coverage);
        Assert.Null(metric.CrapScore);
    }
}



