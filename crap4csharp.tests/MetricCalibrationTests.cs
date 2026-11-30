using System.Text.Json;
using Crap4CSharp;

namespace Crap4CSharp.Tests;

public class MetricCalibrationTests
{
    [Fact]
    public void Analyze_MatchesCheckedInMetricCalibrationFixtures()
    {
        var fixtureDirectory = Path.Combine(AppContext.BaseDirectory, "Fixtures", "MetricCalibration");
        var sourceFile = Path.Combine(fixtureDirectory, "MetricCalibration.cs");
        var coverageFile = Path.Combine(fixtureDirectory, "coverage.cobertura.xml");
        var expectedMetricsFile = Path.Combine(fixtureDirectory, "expected-metrics.json");
        var coverage = new CoberturaCoverageReader().Read(coverageFile);
        var actualMetrics = new CSharpAnalyzer()
            .Analyze([sourceFile], coverage)
            .ToDictionary(metric => metric.Method, StringComparer.Ordinal);

        using var expectedDocument = JsonDocument.Parse(File.ReadAllText(expectedMetricsFile));
        var expectedMetrics = expectedDocument.RootElement.EnumerateArray().ToArray();
        Assert.Equal(expectedMetrics.Length, actualMetrics.Count);

        foreach (var expectedMetric in expectedMetrics)
        {
            var method = expectedMetric.GetProperty("method").GetString()!;
            Assert.True(actualMetrics.TryGetValue(method, out var actual), $"Expected metric '{method}' was not analyzed.");
            Assert.Equal(expectedMetric.GetProperty("complexity").GetInt32(), actual!.Complexity);
            AssertNullableMetric(expectedMetric.GetProperty("coverage"), actual.Coverage);
            AssertNullableMetric(expectedMetric.GetProperty("crapScore"), actual.CrapScore);
        }
    }

    private static void AssertNullableMetric(JsonElement expected, double? actual)
    {
        if (expected.ValueKind == JsonValueKind.Null)
        {
            Assert.Null(actual);
            return;
        }

        Assert.NotNull(actual);
        Assert.Equal(expected.GetDouble(), actual.Value, precision: 10);
    }
}
