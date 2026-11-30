using System.Text.Json;
using System.Text.RegularExpressions;

namespace Crap4CSharp;

public sealed record BaselineMetric(
    string File,
    string Method,
    int Line,
    int Complexity,
    double? Coverage,
    double? CrapScore);

public sealed record BaselineSnapshot(
    int Version,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<BaselineMetric> Metrics);

public sealed record BaselineRegression(
    string File,
    string Method,
    int Line,
    BaselineRegressionKind Kind,
    double? PreviousScore,
    double CurrentScore);

public sealed record BaselineComparison(
    int MatchedMethods,
    int NewMethods,
    int ImprovedMethods,
    int UncomparedMethods,
    IReadOnlyList<BaselineRegression> Regressions);

public enum BaselineRegressionKind
{
    NewMethodAboveThreshold,
    ScoreIncreased
}

public static class BaselineComparisonService
{
    public const int CurrentVersion = 1;
    public const string DefaultFileName = ".crap4csharp-baseline.json";

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static readonly Regex GeneratedExecutableLocation = new(@"<(lambda|anonymous)@\d+:\d+>", RegexOptions.CultureInvariant);

    public static string ResolvePath(string? baselinePath, string currentDirectory) =>
        Path.GetFullPath(baselinePath ?? DefaultFileName, currentDirectory);

    public static BaselineSnapshot CreateSnapshot(IReadOnlyList<MethodMetric> metrics, string root)
    {
        var fullRoot = ResolveIdentityRoot(root);
        var baselineMetrics = metrics
            .Select(metric => new BaselineMetric(
                Path.GetRelativePath(fullRoot, Path.GetFullPath(metric.File, fullRoot)).Replace('\\', '/'),
                metric.Method,
                metric.Line,
                metric.Complexity,
                metric.Coverage,
                metric.CrapScore))
            .OrderBy(metric => metric.File, StringComparer.OrdinalIgnoreCase)
            .ThenBy(metric => metric.Method, StringComparer.Ordinal)
            .ThenBy(metric => metric.Line)
            .ToArray();

        return new BaselineSnapshot(CurrentVersion, DateTimeOffset.UtcNow, baselineMetrics);
    }

    public static void Write(string path, IReadOnlyList<MethodMetric> metrics, string root)
    {
        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        var snapshot = CreateSnapshot(metrics, root);
        File.WriteAllText(fullPath, JsonSerializer.Serialize(snapshot, JsonOptions) + Environment.NewLine);
    }

    public static BaselineSnapshot Read(string path)
    {
        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException(
                $"Baseline file was not found: {fullPath}. Create one with --update-baseline.",
                fullPath);
        }

        BaselineSnapshot? snapshot;
        try
        {
            snapshot = JsonSerializer.Deserialize<BaselineSnapshot>(File.ReadAllText(fullPath));
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Baseline file is not valid JSON: {fullPath}", exception);
        }

        if (snapshot is null || snapshot.Version != CurrentVersion || snapshot.Metrics is null)
        {
            throw new InvalidDataException(
                $"Baseline file has an unsupported or invalid format: {fullPath}. Expected version {CurrentVersion}.");
        }

        if (snapshot.Metrics.Any(metric =>
                string.IsNullOrWhiteSpace(metric.File)
                || string.IsNullOrWhiteSpace(metric.Method)
                || metric.Line < 1
                || metric.Complexity < 1
                || metric.Coverage is < 0 or > 1
                || metric.CrapScore is < 0
                || metric.Coverage is { } coverage && !double.IsFinite(coverage)
                || metric.CrapScore is { } score && !double.IsFinite(score)))
        {
            throw new InvalidDataException($"Baseline file contains invalid method metrics: {fullPath}");
        }

        return snapshot;
    }

    public static BaselineComparison Compare(
        IReadOnlyList<MethodMetric> metrics,
        string root,
        BaselineSnapshot snapshot,
        double threshold)
    {
        var current = CreateSnapshot(metrics, root).Metrics;
        var previousGroups = snapshot.Metrics
            .GroupBy(MetricIdentity.From)
            .ToDictionary(group => group.Key, group => group.OrderBy(metric => metric.Line).ToList(), MetricIdentityComparer.Instance);
        var regressions = new List<BaselineRegression>();
        var matchedMethods = 0;
        var newMethods = 0;
        var improvedMethods = 0;
        var uncomparedMethods = 0;

        foreach (var currentGroup in current.GroupBy(MetricIdentity.From))
        {
            var identity = currentGroup.Key;
            var currentMetrics = currentGroup.OrderBy(metric => metric.Line).ToArray();
            if (!previousGroups.TryGetValue(identity, out var previousMetrics))
            {
                AddNewMethods(currentMetrics, threshold, regressions, ref newMethods);
                continue;
            }

            foreach (var metric in currentMetrics)
            {
                if (previousMetrics.Count == 0)
                {
                    AddNewMethod(metric, threshold, regressions, ref newMethods);
                    continue;
                }

                var closestIndex = 0;
                var closestDistance = Math.Abs((long)previousMetrics[0].Line - metric.Line);
                for (var index = 1; index < previousMetrics.Count; index++)
                {
                    var distance = Math.Abs((long)previousMetrics[index].Line - metric.Line);
                    if (distance < closestDistance)
                    {
                        closestIndex = index;
                        closestDistance = distance;
                    }
                }

                var previous = previousMetrics[closestIndex];
                previousMetrics.RemoveAt(closestIndex);
                matchedMethods++;

                if (metric.CrapScore is not { } currentScore || previous.CrapScore is not { } previousScore)
                {
                    uncomparedMethods++;
                    continue;
                }

                if (currentScore > previousScore)
                {
                    regressions.Add(new BaselineRegression(
                        metric.File,
                        metric.Method,
                        metric.Line,
                        BaselineRegressionKind.ScoreIncreased,
                        previousScore,
                        currentScore));
                }
                else if (currentScore < previousScore)
                {
                    improvedMethods++;
                }
            }
        }

        return new BaselineComparison(
            matchedMethods,
            newMethods,
            improvedMethods,
            uncomparedMethods,
            regressions
                .OrderByDescending(regression => regression.CurrentScore)
                .ThenBy(regression => regression.File, StringComparer.OrdinalIgnoreCase)
                .ThenBy(regression => regression.Line)
                .ToArray());
    }

    private static void AddNewMethods(
        IEnumerable<BaselineMetric> metrics,
        double threshold,
        ICollection<BaselineRegression> regressions,
        ref int newMethods)
    {
        foreach (var metric in metrics)
        {
            AddNewMethod(metric, threshold, regressions, ref newMethods);
        }
    }

    private static void AddNewMethod(
        BaselineMetric metric,
        double threshold,
        ICollection<BaselineRegression> regressions,
        ref int newMethods)
    {
        newMethods++;
        if (metric.CrapScore is { } score && score > threshold)
        {
            regressions.Add(new BaselineRegression(
                metric.File,
                metric.Method,
                metric.Line,
                BaselineRegressionKind.NewMethodAboveThreshold,
                null,
                score));
        }
    }

    private static string ResolveIdentityRoot(string root)
    {
        var fullRoot = Path.GetFullPath(root);
        var directory = new DirectoryInfo(fullRoot);
        while (directory is not null)
        {
            var gitMetadata = Path.Combine(directory.FullName, ".git");
            if (Directory.Exists(gitMetadata) || File.Exists(gitMetadata))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return fullRoot;
    }

    private readonly record struct MetricIdentity(string File, string Method)
    {
        public static MetricIdentity From(BaselineMetric metric) => new(
            metric.File.Replace('\\', '/'),
            GeneratedExecutableLocation.Replace(metric.Method, match => $"<{match.Groups[1].Value}>"));
    }

    private sealed class MetricIdentityComparer : IEqualityComparer<MetricIdentity>
    {
        public static MetricIdentityComparer Instance { get; } = new();

        public bool Equals(MetricIdentity x, MetricIdentity y) =>
            PathComparer.Instance.Equals(x.File, y.File)
            && StringComparer.Ordinal.Equals(x.Method, y.Method);

        public int GetHashCode(MetricIdentity identity) =>
            HashCode.Combine(PathComparer.Instance.GetHashCode(identity.File), StringComparer.Ordinal.GetHashCode(identity.Method));
    }
}

public static class BaselineReportWriter
{
    public static void Write(BaselineComparison comparison, double threshold, TextWriter output)
    {
        output.WriteLine(
            $"Baseline comparison: {comparison.MatchedMethods} matched, {comparison.NewMethods} new, " +
            $"{comparison.ImprovedMethods} improved, {comparison.UncomparedMethods} without comparable scores, " +
            $"{comparison.Regressions.Count} regression(s).");

        foreach (var regression in comparison.Regressions)
        {
            var details = regression.Kind switch
            {
                BaselineRegressionKind.NewMethodAboveThreshold =>
                    $"new score {regression.CurrentScore:F2} exceeds threshold {threshold:F2}",
                BaselineRegressionKind.ScoreIncreased =>
                    $"score increased from {regression.PreviousScore!.Value:F2} to {regression.CurrentScore:F2}",
                _ => throw new ArgumentOutOfRangeException(nameof(regression.Kind))
            };
            output.WriteLine($"Regression: {regression.File}:{regression.Line} {regression.Method} ({details}).");
        }
    }
}
