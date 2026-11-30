using System.Diagnostics;
using Crap4CSharp;

namespace Crap4CSharp.Tests;

[CollectionDefinition("Console Output", DisableParallelization = true)]
public sealed class ConsoleOutputCollection { }

[Collection("Console Output")]
public class ApplicationSelectionTests
{
    [Fact]
    public async Task RunAsync_RunsOnlyExplicitTestProjectsForCoverage()
    {
        using var fixture = DirectoryFixture.Create();
        var analysisProject = CreateProject(fixture.Path, "Application.csproj");
        var firstTestProject = CreateProject(fixture.Path, "First.Tests.csproj");
        var secondTestProject = CreateProject(fixture.Path, "Second.Tests.csproj");
        File.WriteAllText(Path.Combine(fixture.Path, "Source.cs"), "public class Source { public void Work() { } }");
        var runner = new RecordingTestRunner();

        var result = await RunWithCapturedConsoleAsync(
            ["--project", analysisProject, "--test-project", firstTestProject, "--test-project", secondTestProject],
            runner);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal([firstTestProject, secondTestProject], runner.SelectedProjects);
        Assert.Equal(0, runner.DefaultRunCount);
        Assert.Equal(2, runner.WrittenReportCount);
    }

    [Fact]
    public async Task RunAsync_PreservesDefaultTestCommandWhenNoTestProjectIsSpecified()
    {
        using var fixture = DirectoryFixture.Create();
        var analysisProject = CreateProject(fixture.Path, "Application.csproj");
        File.WriteAllText(Path.Combine(fixture.Path, "Source.cs"), "public class Source { public void Work() { } }");
        var runner = new RecordingTestRunner();

        var result = await RunWithCapturedConsoleAsync(["--project", analysisProject], runner);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(1, runner.DefaultRunCount);
        Assert.Null(runner.DefaultCommand);
        Assert.Empty(runner.SelectedProjects);
    }

    [Fact]
    public async Task RunAsync_ChangedAnalyzesOnlyChangedFilesFromSelectedProject()
    {
        using var fixture = GitRepositoryFixture.Create();
        var analysisProject = CreateProject(fixture.Path, "Application.csproj");
        var changedSource = Path.Combine(fixture.Path, "Changed.cs");
        var unchangedSource = Path.Combine(fixture.Path, "Unchanged.cs");
        File.WriteAllText(changedSource, "public class Changed { public void ChangedMethod() { } }");
        File.WriteAllText(unchangedSource, "public class Unchanged { public void UnchangedMethod() { } }");
        await InitializeGitRepositoryAsync(fixture.Path);
        File.WriteAllText(changedSource, "public class Changed { public void ChangedMethod() { if (true) { } } }");

        var result = await RunWithCapturedConsoleAndReturnOutputAsync(
            ["--project", analysisProject, "--changed", "--skip-tests"],
            new RecordingTestRunner());

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("ChangedMethod", result.Output);
        Assert.DoesNotContain("UnchangedMethod", result.Output);
    }

    [Fact]
    public async Task RunAsync_PlanShowsChangedUnitsAndTestCommandWithoutRunningTestsOrCreatingResults()
    {
        using var fixture = GitRepositoryFixture.Create();
        var analysisProject = CreateProject(fixture.Path, "Application.csproj");
        var testProject = CreateProject(fixture.Path, "Selected.Tests.csproj");
        var sourceFile = Path.Combine(fixture.Path, "Source.cs");
        File.WriteAllText(sourceFile, "public class Source { public void Work() { } }");
        await InitializeGitRepositoryAsync(fixture.Path);
        File.WriteAllText(sourceFile, "public class Source { public void Work() { if (true) { } } }");
        var runner = new RecordingTestRunner();

        var result = await RunWithCapturedConsoleAndReturnOutputAsync(
            ["--project", analysisProject, "--changed", "--test-project", testProject, "--plan"],
            runner);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Execution plan (preview only)", result.Output);
        Assert.Contains("Source files: 1", result.Output);
        Assert.Contains($"  {Path.GetRelativePath(fixture.Path, sourceFile)}", result.Output);
        Assert.Contains("Source.cs:", result.Output);
        Assert.Contains("Work", result.Output);
        Assert.Contains("full test suite in 1 selected project(s); no test filter is applied", result.Output);
        Assert.Contains(DotnetTestRunner.FormatProjectCommand(testProject, Path.Combine(fixture.Path, ".crap4csharp-test-results", "project-001")), result.Output);
        Assert.Contains("No tests were run", result.Output);
        Assert.Contains("Results cleanup:", result.Output);
        Assert.Empty(runner.SelectedProjects);
        Assert.Equal(0, runner.DefaultRunCount);
        Assert.False(Directory.Exists(Path.Combine(fixture.Path, ".crap4csharp-test-results")));
    }

    [Fact]
    public async Task RunAsync_ChangedPlanInfersTransitiveTestProjectFromSolutionGraph()
    {
        using var fixture = GitRepositoryFixture.Create();
        var analysisProject = CreateProject(fixture.Path, "Application.csproj");
        var testProject = CreateProject(fixture.Path, "Selected.Tests.csproj");
        File.WriteAllText(testProject,
            "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><IsTestProject>true</IsTestProject></PropertyGroup>" +
            "<ItemGroup><ProjectReference Include=\"Application.csproj\" /></ItemGroup></Project>");
        var sourceFile = Path.Combine(fixture.Path, "Source.cs");
        File.WriteAllText(sourceFile, "public class Source { public void Work() { } }");
        WriteSolution(fixture.Path, "Application.csproj", "Selected.Tests.csproj");
        await InitializeGitRepositoryAsync(fixture.Path);
        File.WriteAllText(sourceFile, "public class Source { public void Work() { if (true) { } } }");
        var runner = new RecordingTestRunner();

        var result = await RunWithCapturedConsoleAndReturnOutputAsync(
            ["--solution", Path.Combine(fixture.Path, "Test.sln"), "--changed", "--plan"],
            runner);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Inferred: Selected.Tests.csproj references (directly or transitively) changed source project(s): Application.csproj", result.Output);
        Assert.Contains(DotnetTestRunner.FormatProjectCommand(
            testProject,
            Path.Combine(fixture.Path, ".crap4csharp-test-results", "project-001")), result.Output);
        Assert.Empty(runner.SelectedProjects);
        Assert.Equal(0, runner.DefaultRunCount);
    }

    [Fact]
    public async Task RunAsync_ChangedInferenceWithoutMatchingTestProjectDoesNotRunSolutionTests()
    {
        using var fixture = GitRepositoryFixture.Create();
        CreateProject(fixture.Path, "Application.csproj");
        var testProject = CreateProject(fixture.Path, "Unrelated.Tests.csproj");
        File.WriteAllText(testProject,
            "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><IsTestProject>true</IsTestProject></PropertyGroup></Project>");
        var sourceFile = Path.Combine(fixture.Path, "Source.cs");
        File.WriteAllText(sourceFile, "public class Source { public void Work() { } }");
        WriteSolution(fixture.Path, "Application.csproj", "Unrelated.Tests.csproj");
        await InitializeGitRepositoryAsync(fixture.Path);
        File.WriteAllText(sourceFile, "public class Source { public void Work() { if (true) { } } }");
        var runner = new RecordingTestRunner();

        var result = await RunWithCapturedConsoleAsync(
            ["--solution", Path.Combine(fixture.Path, "Test.sln"), "--changed"],
            runner);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("No test project", result.Error);
        Assert.Contains("no tests were run", result.Error);
        Assert.Equal(0, runner.DefaultRunCount);
        Assert.Empty(runner.SelectedProjects);
    }

    [Fact]
    public async Task RunAsync_WithNoChangedSourcesFailsBeforeRunningTests()
    {
        using var fixture = GitRepositoryFixture.Create();
        var analysisProject = CreateProject(fixture.Path, "Application.csproj");
        File.WriteAllText(Path.Combine(fixture.Path, "Source.cs"), "public class Source { public void Work() { } }");
        await InitializeGitRepositoryAsync(fixture.Path);
        var runner = new RecordingTestRunner();

        var result = await RunWithCapturedConsoleAsync(["--project", analysisProject, "--changed"], runner);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("No changed C# source files matched", result.Error);
        Assert.Equal(0, runner.DefaultRunCount);
        Assert.Empty(runner.SelectedProjects);
    }

    [Theory]
    [InlineData("--skip-tests")]
    [InlineData("--test-command")]
    [InlineData("--coverage")]
    public async Task RunAsync_RejectsTestProjectWithConflictingOptions(string conflictingOption)
    {
        using var error = new StringWriter();
        var originalError = Console.Error;
        Console.SetError(error);
        try
        {
            var args = new List<string> { "--test-project", "Selected.Tests.csproj", conflictingOption };
            if (conflictingOption is "--test-command" or "--coverage")
            {
                args.Add("value");
            }

            var exitCode = await CrapApplication.RunAsync(args.ToArray(), new RecordingTestRunner());

            Assert.Equal(1, exitCode);
            Assert.Contains("--test-project cannot be used with", error.ToString());
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    [Theory]
    [InlineData("Missing.Tests.csproj")]
    [InlineData("NotAProject.txt")]
    public async Task RunAsync_RejectsMissingOrNonProjectTestPaths(string testProject)
    {
        using var fixture = DirectoryFixture.Create();
        var analysisProject = CreateProject(fixture.Path, "Application.csproj");
        var runner = new RecordingTestRunner();

        var result = await RunWithCapturedConsoleAsync(
            ["--project", analysisProject, "--test-project", testProject],
            runner);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(testProject.EndsWith(".txt", StringComparison.Ordinal) ? "must be a .csproj" : "was not found", result.Error);
        Assert.Equal(0, runner.DefaultRunCount);
        Assert.Empty(runner.SelectedProjects);
    }

    [Fact]
    public async Task RunAsync_HelpListsChangedFilesAndTestProjectSelection()
    {
        using var output = new StringWriter();
        var originalOutput = Console.Out;
        Console.SetOut(output);
        try
        {
            var exitCode = await CrapApplication.RunAsync(["--help"]);

            Assert.Equal(0, exitCode);
            Assert.Contains("--changed", output.ToString());
            Assert.Contains("--test-project <file>", output.ToString());
            Assert.Contains("--plan", output.ToString());
        }
        finally
        {
            Console.SetOut(originalOutput);
        }
    }

    private static string CreateProject(string root, string name)
    {
        var path = Path.Combine(root, name);
        File.WriteAllText(path, "<Project Sdk=\"Microsoft.NET.Sdk\" />");
        return path;
    }

    private static void WriteSolution(string root, params string[] projectNames)
    {
        var projects = projectNames.Select((name, index) =>
            $"Project(\"{{00000000-0000-0000-0000-{index + 1:D12}}}\") = \"{Path.GetFileNameWithoutExtension(name)}\", \"{name}\", \"{{10000000-0000-0000-0000-{index + 1:D12}}}\"{Environment.NewLine}EndProject");
        File.WriteAllText(
            Path.Combine(root, "Test.sln"),
            "Microsoft Visual Studio Solution File, Format Version 12.00" + Environment.NewLine + string.Join(Environment.NewLine, projects));
    }

    private static async Task<(int ExitCode, string Error)> RunWithCapturedConsoleAsync(string[] args, ITestRunner runner)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var originalOutput = Console.Out;
        var originalError = Console.Error;
        Console.SetOut(output);
        Console.SetError(error);
        try
        {
            var exitCode = await CrapApplication.RunAsync(args, runner);
            return (exitCode, error.ToString());
        }
        finally
        {
            Console.SetOut(originalOutput);
            Console.SetError(originalError);
        }
    }

    private static async Task<(int ExitCode, string Output)> RunWithCapturedConsoleAndReturnOutputAsync(string[] args, ITestRunner runner)
    {
        using var output = new StringWriter();
        var originalOutput = Console.Out;
        Console.SetOut(output);
        try
        {
            var exitCode = await CrapApplication.RunAsync(args, runner);
            return (exitCode, output.ToString());
        }
        finally
        {
            Console.SetOut(originalOutput);
        }
    }

    private static async Task InitializeGitRepositoryAsync(string root)
    {
        await RunGitAsync(root, "init", "--quiet");
        await RunGitAsync(root, "config", "user.email", "crap4csharp-tests@example.invalid");
        await RunGitAsync(root, "config", "user.name", "crap4csharp tests");
        await RunGitAsync(root, "config", "commit.gpgsign", "false");
        await RunGitAsync(root, "add", "--all");
        await RunGitAsync(root, "commit", "--quiet", "-m", "baseline");
    }

    private static async Task RunGitAsync(string root, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "git",
            WorkingDirectory = root,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add("-C");
        startInfo.ArgumentList.Add(root);
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)!;
        var outputTask = process.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        var output = await outputTask;
        var error = await errorTask;
        Assert.True(process.ExitCode == 0, $"git {string.Join(' ', arguments)} failed: {output}{error}");
    }

    private sealed class RecordingTestRunner : ITestRunner
    {
        public List<string> SelectedProjects { get; } = [];
        public int DefaultRunCount { get; private set; }
        public string? DefaultCommand { get; private set; }
        public int WrittenReportCount { get; private set; }

        public Task RunAsync(string root, string? command, CancellationToken cancellationToken = default)
        {
            DefaultRunCount++;
            DefaultCommand = command;
            WriteReport(Path.Combine(root, CoverageFileLocator.DefaultResultsDirectoryName, "default", "coverage.cobertura.xml"));
            return Task.CompletedTask;
        }

        public Task RunProjectsAsync(
            string root,
            IReadOnlyList<string> projectPaths,
            string resultsDirectory,
            CancellationToken cancellationToken = default)
        {
            SelectedProjects.AddRange(projectPaths);
            for (var index = 0; index < projectPaths.Count; index++)
            {
                WriteReport(Path.Combine(resultsDirectory, $"project-{index + 1:D3}", "coverage.cobertura.xml"));
            }

            return Task.CompletedTask;
        }

        private void WriteReport(string reportPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath)!);
            File.WriteAllText(reportPath, "<coverage />");
            File.SetLastWriteTimeUtc(reportPath, DateTime.UtcNow.AddMinutes(1));
            WrittenReportCount++;
        }
    }
}
