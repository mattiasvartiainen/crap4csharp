using Crap4CSharp;

namespace Crap4CSharp.Tests;

public class BaselineComparisonTests
{
    [Fact]
    public void WriteAndRead_StoresRelativePathsAndUnknownCoverage()
    {
        using var fixture = SourceFixture.Create("src/Sample.cs", "public class Sample { }");
        var metric = new MethodMetric(fixture.FilePath, "Run", 1, 1, null, null);
        var baselinePath = Path.Combine(Path.GetDirectoryName(fixture.FilePath)!, "baseline.json");

        var root = Path.GetDirectoryName(Path.GetDirectoryName(fixture.FilePath)!)!;
        BaselineComparisonService.Write(baselinePath, [metric], root);
        var baseline = BaselineComparisonService.Read(baselinePath);

        var stored = Assert.Single(baseline.Metrics);
        Assert.Equal(BaselineComparisonService.CurrentVersion, baseline.Version);
        Assert.Equal("src/Sample.cs", stored.File);
        Assert.Null(stored.Coverage);
        Assert.Null(stored.CrapScore);
    }

    [Fact]
    public void Compare_ReportsIncreasedAndNewHighScoresButNotExistingDebtOrUnknownScores()
    {
        using var fixture = SourceFixture.Create("src/Sample.cs", "public class Sample { }");
        var root = Path.GetDirectoryName(Path.GetDirectoryName(fixture.FilePath)!)!;
        var current = new[]
        {
            new MethodMetric(fixture.FilePath, "Run", 10, 2, 0.25, 3.6875),
            new MethodMetric(fixture.FilePath, "Unknown", 20, 3, 0.5, 4.125),
            new MethodMetric(fixture.FilePath, "Legacy", 30, 8, 0, 520),
            new MethodMetric(fixture.FilePath, "Added", 40, 6, 0, 42)
        };
        var baseline = new BaselineSnapshot(
            BaselineComparisonService.CurrentVersion,
            DateTimeOffset.UtcNow,
            [
                new BaselineMetric("src/Sample.cs", "Run", 9, 2, 0.5, 3),
                new BaselineMetric("src/Sample.cs", "Unknown", 19, 3, null, null),
                new BaselineMetric("src/Sample.cs", "Legacy", 29, 8, 0, 520)
            ]);

        var comparison = BaselineComparisonService.Compare(current, root, baseline, threshold: 30);

        Assert.Equal(3, comparison.MatchedMethods);
        Assert.Equal(1, comparison.NewMethods);
        Assert.Equal(1, comparison.UncomparedMethods);
        Assert.Equal(2, comparison.Regressions.Count);
        Assert.Contains(comparison.Regressions, regression =>
            regression.Method == "Run" && regression.Kind == BaselineRegressionKind.ScoreIncreased);
        Assert.Contains(comparison.Regressions, regression =>
            regression.Method == "Added" && regression.Kind == BaselineRegressionKind.NewMethodAboveThreshold);
        Assert.DoesNotContain(comparison.Regressions, regression => regression.Method == "Legacy");
    }

    [Fact]
    public void Compare_MatchesGeneratedExecutableWhenItsSourcePositionMoves()
    {
        using var fixture = SourceFixture.Create("src/Sample.cs", "public class Sample { }");
        var root = Path.GetDirectoryName(Path.GetDirectoryName(fixture.FilePath)!)!;
        var baseline = new BaselineSnapshot(
            BaselineComparisonService.CurrentVersion,
            DateTimeOffset.UtcNow,
            [new BaselineMetric("src/Sample.cs", "Run.<lambda@4:12>", 4, 2, 1, 2)]);
        var current = new[]
        {
            new MethodMetric(fixture.FilePath, "Run.<lambda@8:12>", 8, 2, 1, 2)
        };

        var comparison = BaselineComparisonService.Compare(current, root, baseline, threshold: 30);

        Assert.Equal(1, comparison.MatchedMethods);
        Assert.Empty(comparison.Regressions);
        Assert.Equal(0, comparison.NewMethods);
    }

    [Fact]
    public void Compare_UsesRepositoryRelativePathsAcrossSolutionAndProjectRoots()
    {
        using var fixture = SourceFixture.Create("src/Sample.cs", "public class Sample { }");
        var repositoryRoot = Path.GetDirectoryName(Path.GetDirectoryName(fixture.FilePath)!)!;
        Directory.CreateDirectory(Path.Combine(repositoryRoot, ".git"));
        var metric = new MethodMetric(fixture.FilePath, "Run", 1, 2, 1, 2);
        var baseline = BaselineComparisonService.CreateSnapshot([metric], repositoryRoot);

        var comparison = BaselineComparisonService.Compare(
            [metric],
            Path.GetDirectoryName(fixture.FilePath)!,
            baseline,
            threshold: 30);

        Assert.Equal("src/Sample.cs", Assert.Single(baseline.Metrics).File);
        Assert.Equal(1, comparison.MatchedMethods);
        Assert.Equal(0, comparison.NewMethods);
        Assert.Empty(comparison.Regressions);
    }

    [Fact]
    public void Read_RejectsUnsupportedBaselineVersion()
    {
        using var fixture = SourceFixture.Create("baseline.json", "{ \"Version\": 99, \"Metrics\": [] }");

        var exception = Assert.Throws<InvalidDataException>(() => BaselineComparisonService.Read(fixture.FilePath));

        Assert.Contains("unsupported or invalid format", exception.Message);
    }
}
