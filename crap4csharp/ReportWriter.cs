using System.Text.Json;

namespace Crap4CSharp;

public static class ReportWriter
{
    public static void WriteTable(IReadOnlyList<MethodMetric> metrics)
    {
        Console.WriteLine("CRAP score analysis");
        Console.WriteLine("Score    Coverage  CC  Executable unit");
        Console.WriteLine("-------  --------  --  ------");
        foreach (var metric in metrics)
        {
            Console.WriteLine($"{metric.CrapScoreDisplay,7}  {metric.CoverageDisplay,8}  {metric.Complexity,2}  {metric.File}:{metric.Line} {metric.Method}");
        }

        if (metrics.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine($"Methods: {metrics.Count}; worst score: {metrics[0].CrapScoreDisplay}");
        }
    }

    public static void WriteJson(IReadOnlyList<MethodMetric> metrics) => Console.WriteLine(JsonSerializer.Serialize(metrics, new JsonSerializerOptions { WriteIndented = true }));
}
