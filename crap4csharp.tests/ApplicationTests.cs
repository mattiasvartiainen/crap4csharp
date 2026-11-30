using Crap4CSharp;

namespace Crap4CSharp.Tests;

[Collection("Console Output")]
public class ApplicationTests
{
    [Fact]
    public async Task RunAsync_HelpReturnsSuccessAndDescribesUsage()
    {
        await using var output = new StringWriter();
        await using var error = new StringWriter();
        var originalOutput = Console.Out;
        var originalError = Console.Error;
        Console.SetOut(output);
        Console.SetError(error);
        try
        {
            var exitCode = await CrapApplication.RunAsync(["--help"]);

            Assert.Equal(0, exitCode);
            Assert.Contains("Usage: crap4csharp [paths] [options]", output.ToString());
            Assert.Contains("--project <file>", output.ToString());
            Assert.Contains("--solution <file>", output.ToString());
            Assert.Contains("--baseline <file>", output.ToString());
            Assert.Contains("--update-baseline", output.ToString());
            Assert.Contains("--top <count>", output.ToString());
            Assert.Contains("--min-score <number>", output.ToString());
            Assert.Contains("--sort <field>", output.ToString());
            Assert.Contains("--relative-paths", output.ToString());
            Assert.Contains("--examples", output.ToString());
            Assert.Contains("--guide", output.ToString());
            Assert.DoesNotContain("Error:", error.ToString());
        }
        finally
        {
            Console.SetOut(originalOutput);
            Console.SetError(originalError);
        }
    }

    [Fact]
    public async Task RunAsync_ExamplesPrintBundledCommandExamples()
    {
        await using var output = new StringWriter();
        var originalOutput = Console.Out;
        Console.SetOut(output);
        try
        {
            var exitCode = await CrapApplication.RunAsync(["--examples"]);

            Assert.Equal(0, exitCode);
            Assert.Contains("crap4csharp --solution Company.sln", output.ToString());
            Assert.Contains("--update-baseline", output.ToString());
            Assert.Contains("--baseline .crap4csharp-baseline.json", output.ToString());
            Assert.Contains("--test-project tests/Orders.Tests/Orders.Tests.csproj", output.ToString());
            Assert.DoesNotContain("What gets selected", output.ToString());
            Assert.DoesNotContain("##", output.ToString());
        }
        finally
        {
            Console.SetOut(originalOutput);
        }
    }

    [Fact]
    public async Task RunAsync_GuideExplainsChangedFileAndTestProjectLimits()
    {
        await using var output = new StringWriter();
        var originalOutput = Console.Out;
        Console.SetOut(output);
        try
        {
            var exitCode = await CrapApplication.RunAsync(["--guide"]);

            Assert.Equal(0, exitCode);
            Assert.Contains("not limited to changes since the", output.ToString());
            Assert.Contains("Every executable", output.ToString());
            Assert.Contains("full test suite", output.ToString());
            Assert.Contains("--update-baseline", output.ToString());
            Assert.Contains("--baseline", output.ToString());
            Assert.DoesNotContain("##", output.ToString());
        }
        finally
        {
            Console.SetOut(originalOutput);
        }
    }

    [Fact]
    public async Task RunAsync_BaselineUpdateThenComparisonFailsOnScoreRegression()
    {
        using var fixture = SourceFixture.Create(
            "Sample.cs",
            "public class Sample { public void Run(bool first, bool second) { if (first) { } if (second) { } } }");
        using var covered = CoberturaFixture.Create(fixture.FilePath, "<line number=\"1\" hits=\"1\" />");
        using var uncovered = CoberturaFixture.Create(fixture.FilePath, "<line number=\"1\" hits=\"0\" />");
        var baselinePath = Path.Combine(Path.GetDirectoryName(fixture.FilePath)!, "baseline.json");
        await using var output = new StringWriter();
        await using var error = new StringWriter();
        var originalOutput = Console.Out;
        var originalError = Console.Error;
        Console.SetOut(output);
        Console.SetError(error);
        try
        {
            var updateExitCode = await CrapApplication.RunAsync([
                fixture.FilePath,
                "--skip-tests",
                "--coverage", covered.FilePath,
                "--baseline", baselinePath,
                "--update-baseline"]);

            Assert.Equal(0, updateExitCode);
            Assert.Contains("Baseline updated:", error.ToString());
            Assert.Single(BaselineComparisonService.Read(baselinePath).Metrics);

            error.GetStringBuilder().Clear();
            var compareExitCode = await CrapApplication.RunAsync([
                fixture.FilePath,
                "--skip-tests",
                "--coverage", uncovered.FilePath,
                "--baseline", baselinePath]);

            Assert.Equal(2, compareExitCode);
            Assert.Contains("score increased from", error.ToString());
            Assert.Contains("baseline regression(s) detected", error.ToString());
        }
        finally
        {
            Console.SetOut(originalOutput);
            Console.SetError(originalError);
        }
    }

    [Fact]
    public async Task RunAsync_UpdateBaselineAcceptsExistingHighScore()
    {
        using var fixture = SourceFixture.Create(
            "Sample.cs",
            "public class Sample { public void Run(bool a, bool b, bool c, bool d, bool e, bool f) { if (a) { } if (b) { } if (c) { } if (d) { } if (e) { } if (f) { } } }");
        using var coverage = CoberturaFixture.Create(fixture.FilePath, "<line number=\"1\" hits=\"0\" />");
        var baselinePath = Path.Combine(Path.GetDirectoryName(fixture.FilePath)!, "baseline.json");
        await using var error = new StringWriter();
        var originalError = Console.Error;
        Console.SetError(error);
        try
        {
            var exitCode = await CrapApplication.RunAsync([
                fixture.FilePath,
                "--skip-tests",
                "--coverage", coverage.FilePath,
                "--baseline", baselinePath,
                "--update-baseline"]);

            Assert.Equal(0, exitCode);
            Assert.True(Assert.Single(BaselineComparisonService.Read(baselinePath).Metrics).CrapScore > 30);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    [Fact]
    public async Task RunAsync_RejectsReplacingFullBaselineWithChangedOnlyResults()
    {
        await using var error = new StringWriter();
        var originalError = Console.Error;
        Console.SetError(error);
        try
        {
            var exitCode = await CrapApplication.RunAsync(["--changed", "--update-baseline"]);

            Assert.Equal(1, exitCode);
            Assert.Contains("--update-baseline cannot be used with --changed", error.ToString());
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    [Fact]
    public async Task RunAsync_ProjectAndSolutionOptionsCannotBeCombined()
    {
        using var error = new StringWriter();
        var originalError = Console.Error;
        Console.SetError(error);
        try
        {
            var exitCode = await CrapApplication.RunAsync([
                "--project", "Orders.csproj",
                "--solution", "Company.sln"]);

            Assert.Equal(1, exitCode);
            Assert.Contains("cannot be used together", error.ToString());
        }
        finally
        {
            Console.SetError(originalError);
        }
    }
}

