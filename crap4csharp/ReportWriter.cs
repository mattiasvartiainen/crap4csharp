using System.Text.Json;

namespace Crap4CSharp;

public enum ReportSortOrder
{
    Score,
    Complexity,
    Coverage,
    Location
}

public sealed record ReportOptions(
    int? Top = null,
    double? MinimumScore = null,
    ReportSortOrder Sort = ReportSortOrder.Score,
    bool RelativePaths = false);

public static class ReportWriter
{
    public static IReadOnlyList<MethodMetric> Prepare(
        IReadOnlyList<MethodMetric> metrics,
        ReportOptions? options = null,
        string? analysisRoot = null)
    {
        options ??= new ReportOptions();
        IEnumerable<MethodMetric> reportMetrics = metrics;
        if (options.RelativePaths && analysisRoot is not null)
        {
            var fullRoot = Path.GetFullPath(analysisRoot);
            reportMetrics = reportMetrics.Select(metric => metric with
            {
                File = Path.GetRelativePath(fullRoot, Path.GetFullPath(metric.File, fullRoot))
            });
        }

        reportMetrics = options.Sort switch
        {
            ReportSortOrder.Score => reportMetrics
                .OrderBy(metric => metric.CrapScore is null)
                .ThenByDescending(metric => metric.CrapScore ?? double.MinValue)
                .ThenByDescending(metric => metric.Complexity)
                .ThenBy(metric => metric.File, StringComparer.OrdinalIgnoreCase)
                .ThenBy(metric => metric.Line)
                .ThenBy(metric => metric.Method, StringComparer.Ordinal),
            ReportSortOrder.Complexity => reportMetrics
                .OrderByDescending(metric => metric.Complexity)
                .ThenBy(metric => metric.CrapScore is null)
                .ThenByDescending(metric => metric.CrapScore ?? double.MinValue)
                .ThenBy(metric => metric.File, StringComparer.OrdinalIgnoreCase)
                .ThenBy(metric => metric.Line)
                .ThenBy(metric => metric.Method, StringComparer.Ordinal),
            ReportSortOrder.Coverage => reportMetrics
                .OrderBy(metric => metric.Coverage is null)
                .ThenBy(metric => metric.Coverage ?? double.MaxValue)
                .ThenByDescending(metric => metric.Complexity)
                .ThenBy(metric => metric.File, StringComparer.OrdinalIgnoreCase)
                .ThenBy(metric => metric.Line)
                .ThenBy(metric => metric.Method, StringComparer.Ordinal),
            ReportSortOrder.Location => reportMetrics
                .OrderBy(metric => metric.File, StringComparer.OrdinalIgnoreCase)
                .ThenBy(metric => metric.Line)
                .ThenBy(metric => metric.Method, StringComparer.Ordinal),
            _ => throw new ArgumentOutOfRangeException(nameof(options), options.Sort, "Unknown report sort order.")
        };

        if (options.MinimumScore is { } minimumScore)
        {
            reportMetrics = reportMetrics.Where(metric => metric.CrapScore is { } score && score >= minimumScore);
        }

        if (options.Top is { } top)
        {
            reportMetrics = reportMetrics.Take(top);
        }

        return reportMetrics.ToArray();
    }

    public static void WriteTable(IReadOnlyList<MethodMetric> metrics, int? totalCount = null)
    {
        totalCount ??= metrics.Count;
        Console.WriteLine("CRAP score analysis");
        Console.WriteLine("Score    Coverage  CC  Executable unit");
        Console.WriteLine("-------  --------  --  ------");
        foreach (var metric in metrics)
        {
            Console.WriteLine($"{metric.CrapScoreDisplay,7}  {metric.CoverageDisplay,8}  {metric.Complexity,2}  {metric.File}:{metric.Line} {metric.Method}");
        }

        var scoredMetrics = metrics.Where(metric => metric.CrapScore is not null).ToArray();
        var highestScoreDisplay = scoredMetrics.Length > 0
            ? scoredMetrics.Max(metric => metric.CrapScore!.Value).ToString("F2", System.Globalization.CultureInfo.InvariantCulture)
            : "N/A";
        Console.WriteLine();
        Console.WriteLine($"Showing {metrics.Count} of {totalCount} executable unit(s); worst score: {highestScoreDisplay}");
    }

    public static void WriteJson(IReadOnlyList<MethodMetric> metrics) => Console.WriteLine(JsonSerializer.Serialize(metrics, new JsonSerializerOptions { WriteIndented = true }));
}
