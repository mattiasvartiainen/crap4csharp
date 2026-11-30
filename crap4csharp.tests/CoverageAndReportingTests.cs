using System.Text.Json;
using Crap4CSharp;

namespace Crap4CSharp.Tests;

[Collection("Console Output")]
public class CoverageAndReportingTests
{
    [Fact]
    public void CoverageData_MapsCoberturaLinesToAFileRange()
    {
        using var fixture = SourceFixture.Create("src/Sample.cs", "public class Sample { }");
        using var coverage = CoberturaFixture.Create(fixture.FilePath, """
            <line number="1" hits="1" />
            <line number="2" hits="1" />
            <line number="3" hits="1" />
            <line number="4" hits="1" />
            <line number="5" hits="0" />
            <line number="6" hits="0" />
            <line number="8" hits="1" />
            """);

        var data = new CoberturaCoverageReader().Read(coverage.FilePath);

        var result = data.GetCoverage(fixture.FilePath, 1, 8);
        Assert.NotNull(result);
        Assert.Equal(5d / 7d, result.Value, precision: 10);
    }

    [Fact]
    public void WriteJson_ProducesMachineReadableMetrics()
    {
        var metrics = new[]
        {
            new MethodMetric("Sample.cs", "Calculate", 4, 2, 0.5, 2.5)
        };
        using var output = new StringWriter();
        var original = Console.Out;
        Console.SetOut(output);
        try
        {
            ReportWriter.WriteJson(metrics);
        }
        finally
        {
            Console.SetOut(original);
        }

        using var document = JsonDocument.Parse(output.ToString());
        var metric = Assert.Single(document.RootElement.EnumerateArray());
        Assert.Equal("Calculate", metric.GetProperty("Method").GetString());
        Assert.Equal(2, metric.GetProperty("Complexity").GetInt32());
        Assert.Equal(0.5, metric.GetProperty("Coverage").GetDouble());
    }

    [Fact]
    public void Prepare_SortsByCoverageWithUnknownCoverageLast()
    {
        var metrics = new[]
        {
            new MethodMetric("c.cs", "Unknown", 1, 8, null, null),
            new MethodMetric("b.cs", "Covered", 1, 5, 0.9, 5.005),
            new MethodMetric("a.cs", "Uncovered", 1, 2, 0.1, 2.583)
        };

        var report = ReportWriter.Prepare(metrics, new ReportOptions(Sort: ReportSortOrder.Coverage));

        Assert.Equal(["Uncovered", "Covered", "Unknown"], report.Select(metric => metric.Method));
    }

    [Fact]
    public void Prepare_SortsByComplexityAndLocation()
    {
        var metrics = new[]
        {
            new MethodMetric("b.cs", "Complex", 2, 8, null, null),
            new MethodMetric("a.cs", "Later", 9, 3, 1, 3),
            new MethodMetric("a.cs", "Earlier", 2, 3, 1, 3)
        };

        var byComplexity = ReportWriter.Prepare(metrics, new ReportOptions(Sort: ReportSortOrder.Complexity));
        var byLocation = ReportWriter.Prepare(metrics, new ReportOptions(Sort: ReportSortOrder.Location));

        Assert.Equal(["Complex", "Earlier", "Later"], byComplexity.Select(metric => metric.Method));
        Assert.Equal(["Earlier", "Later", "Complex"], byLocation.Select(metric => metric.Method));
    }

    [Fact]
    public void Prepare_AppliesMinimumScoreAndTopAfterSorting()
    {
        var metrics = new[]
        {
            new MethodMetric("a.cs", "Low", 1, 1, 1, 1),
            new MethodMetric("b.cs", "High", 1, 4, 0, 20),
            new MethodMetric("c.cs", "Middle", 1, 2, 0.5, 2.5),
            new MethodMetric("d.cs", "Unknown", 1, 5, null, null)
        };

        var filtered = ReportWriter.Prepare(metrics, new ReportOptions(MinimumScore: 2, Sort: ReportSortOrder.Location));
        var report = ReportWriter.Prepare(metrics, new ReportOptions(Top: 1, Sort: ReportSortOrder.Score));

        Assert.Equal(["High", "Middle"], filtered.Select(metric => metric.Method));
        Assert.Equal("High", Assert.Single(report).Method);
    }

    [Fact]
    public void Prepare_RelativePathsAreOptInAndRootRelative()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var metric = new MethodMetric(Path.Combine(root, "src", "Sample.cs"), "Run", 1, 1, 1, 1);

        var absoluteReport = ReportWriter.Prepare([metric]);
        var relativeReport = ReportWriter.Prepare([metric], new ReportOptions(RelativePaths: true), root);

        Assert.Equal(metric.File, Assert.Single(absoluteReport).File);
        Assert.Equal(Path.Combine("src", "Sample.cs"), Assert.Single(relativeReport).File);
    }

    [Fact]
    public async Task RunAsync_ReportFiltersDoNotChangeThresholdEvaluation()
    {
        using var fixture = SourceFixture.Create(
            "Sample.cs",
            "public class Sample { public void Run(bool first, bool second) { if (first) { } if (second) { } } }");
        using var coverage = CoberturaFixture.Create(fixture.FilePath, "<line number=\"1\" hits=\"0\" />");
        using var output = new StringWriter();
        using var error = new StringWriter();
        var originalOutput = Console.Out;
        var originalError = Console.Error;
        Console.SetOut(output);
        Console.SetError(error);
        try
        {
            var exitCode = await CrapApplication.RunAsync([
                fixture.FilePath,
                "--skip-tests",
                "--coverage", coverage.FilePath,
                "--min-score", "100",
                "--threshold", "1"]);

            Assert.Equal(2, exitCode);
            Assert.Contains("Showing 0 of 1", output.ToString());
            Assert.Contains("exceed the CRAP threshold", error.ToString());
        }
        finally
        {
            Console.SetOut(originalOutput);
            Console.SetError(originalError);
        }
    }
}

