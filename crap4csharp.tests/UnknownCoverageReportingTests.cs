using System.Text.Json;
using Crap4CSharp;

namespace Crap4CSharp.Tests;

[Collection("Console Output")]
public class UnknownCoverageReportingTests
{
    [Fact]
    public void Calculate_ReturnsNullWhenCoverageIsUnknown()
    {
        Assert.Null(CrapCalculator.Calculate(4, null));
    }

    [Fact]
    public void WriteTable_RendersUnknownCoverageAndScoreAsNA()
    {
        var metrics = new[]
        {
            new MethodMetric("Sample.cs", "Unknown", 4, 4, null, null)
        };
        using var output = new StringWriter();
        var original = Console.Out;
        Console.SetOut(output);
        try
        {
            ReportWriter.WriteTable(metrics);
        }
        finally
        {
            Console.SetOut(original);
        }

        var report = output.ToString();
        Assert.Contains("N/A", report);
        Assert.Contains("Executable unit", report);
        Assert.Contains("worst score: N/A", report);
    }

    [Fact]
    public void WriteJson_RendersUnknownCoverageAndScoreAsNull()
    {
        var metrics = new[]
        {
            new MethodMetric("Sample.cs", "Unknown", 4, 4, null, null)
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
        Assert.Equal(JsonValueKind.Null, metric.GetProperty("Coverage").ValueKind);
        Assert.Equal(JsonValueKind.Null, metric.GetProperty("CrapScore").ValueKind);
    }
}
