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
}

