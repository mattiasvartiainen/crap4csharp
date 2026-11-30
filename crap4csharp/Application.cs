using System.Diagnostics;
using System.Globalization;

namespace Crap4CSharp;

public static class CrapApplication
{
    public static async Task<int> RunAsync(string[] args, ITestRunner? testRunner = null)
    {
        try
        {
            var options = Options.Parse(args);
            if (options.ShowHelp)
            {
                PrintHelp();
                return 0;
            }

            if (options.ShowExamples)
            {
                UsageDocumentation.WriteExamples(Console.Out);
                return 0;
            }

            if (options.ShowGuide)
            {
                UsageDocumentation.WriteGuide(Console.Out);
                return 0;
            }

            var currentDirectory = Directory.GetCurrentDirectory();
            var root = options.ProjectPath is not null
                ? AnalysisRootResolver.ResolveExplicitFile(currentDirectory, options.ProjectPath, "--project", ".csproj")
                : options.SolutionPath is not null
                    ? AnalysisRootResolver.ResolveExplicitFile(currentDirectory, options.SolutionPath, "--solution", ".sln", ".slnx")
                    : AnalysisRootResolver.Resolve(currentDirectory, options.Paths);
            var configuration = AnalysisConfiguration.Load(root, options.ConfigPath, currentDirectory);
            var testProjects = ResolveTestProjects(options.TestProjects, currentDirectory);
            IReadOnlyList<InferredTestProject> inferredTestProjects = [];
            IReadOnlyList<string>? files = null;
            if (options.ChangedOnly)
            {
                files = FindSourceFiles(root, options, configuration);
                var changedFiles = await new GitChangedFileReader().ReadAsync(root);
                files = new ChangedSourceSelector().Select(files, changedFiles);
            }

            files ??= FindSourceFiles(root, options, configuration);
            if (ShouldInferTestProjects(options))
            {
                var projectScope = FindProjectScope(root, options, files);
                inferredTestProjects = new ProjectTestProjectResolver(new MsBuildEvaluatedProjectReader())
                    .Resolve(projectScope, files);
                testProjects = inferredTestProjects.Select(project => project.ProjectPath).ToArray();
            }

            if (options.PreviewPlan)
            {
                WritePlan(root, files, testProjects, options, inferredTestProjects);
                return 0;
            }

            var baselineSnapshot = options.BaselinePath is not null && !options.UpdateBaseline
                ? BaselineComparisonService.Read(BaselineComparisonService.ResolvePath(options.BaselinePath, currentDirectory))
                : null;
            var coveragePath = options.CoveragePath;
            IReadOnlyList<string> generatedCoveragePaths = [];
            if (coveragePath is null && !options.SkipTests)
            {
                var resultsDirectory = CoverageFileLocator.PrepareDefaultResultsDirectory(root);
                var testStartedAtUtc = DateTime.UtcNow;
                var runner = testRunner ?? new DotnetTestRunner();
                if (testProjects.Count > 0)
                {
                    await runner.RunProjectsAsync(root, testProjects, resultsDirectory);
                    generatedCoveragePaths = CoverageFileLocator.FindFreshCoverageFiles(root, testStartedAtUtc, resultsDirectory);
                }
                else
                {
                    await runner.RunAsync(root, options.TestCommand);
                    coveragePath = options.TestCommand is null
                        ? CoverageFileLocator.FindFreshCoverageFile(root, testStartedAtUtc, resultsDirectory)
                        : CoverageFileLocator.FindFreshCoverageFile(root, testStartedAtUtc);
                }
            }

            var coverageReader = new CoberturaCoverageReader();
            var coverage = coveragePath is not null
                ? coverageReader.Read(Path.GetFullPath(coveragePath), root)
                : generatedCoveragePaths.Count > 0
                    ? coverageReader.Read(generatedCoveragePaths, root)
                    : null;
            var metrics = new CSharpAnalyzer().Analyze(files, coverage);
            BaselineComparison? baselineComparison = null;
            if (options.UpdateBaseline)
            {
                var baselinePath = BaselineComparisonService.ResolvePath(options.BaselinePath, currentDirectory);
                BaselineComparisonService.Write(baselinePath, metrics, root);
                await Console.Error.WriteLineAsync($"Baseline updated: {baselinePath} ({metrics.Count} executable unit(s)).");
            }
            else if (options.BaselinePath is not null)
            {
                baselineComparison = BaselineComparisonService.Compare(metrics, root, baselineSnapshot!, options.Threshold);
                BaselineReportWriter.Write(baselineComparison, options.Threshold, Console.Error);
            }

            var reportMetrics = ReportWriter.Prepare(
                metrics,
                new ReportOptions(options.Top, options.MinimumScore, options.Sort, options.RelativePaths),
                root);
            if (options.Format == OutputFormat.Json)
            {
                ReportWriter.WriteJson(reportMetrics);
            }
            else
            {
                ReportWriter.WriteTable(reportMetrics, metrics.Count);
            }

            if (baselineComparison is not null)
            {
                if (baselineComparison.Regressions.Count > 0)
                {
                    await Console.Error.WriteLineAsync($"{baselineComparison.Regressions.Count} baseline regression(s) detected.");
                    return 2;
                }

                return 0;
            }

            if (options.UpdateBaseline)
            {
                return 0;
            }

            var offenders = metrics.Where(metric => metric.CrapScore is { } score && score > options.Threshold).ToArray();
            if (offenders.Length > 0)
            {
                await Console.Error.WriteLineAsync($"{offenders.Length} method(s) exceed the CRAP threshold of {options.Threshold:F2}.");
                return 2;
            }

            return 0;
        }
        catch (ArgumentException exception)
        {
            await Console.Error.WriteLineAsync($"Error: {exception.Message}");
            await Console.Error.WriteLineAsync("Run 'crap4csharp --help' for usage.");
            return 1;
        }
        catch (Exception exception)
        {
            await Console.Error.WriteLineAsync($"Error: {exception.Message}");
            return 1;
        }
    }


    private static IReadOnlyList<string> FindSourceFiles(string root, Options options, AnalysisConfiguration configuration)
    {
        if (options.ProjectPath is null && options.SolutionPath is null)
        {
            return new RecursiveSourceScanner().Find(root, options.Paths, configuration);
        }

        var files = options.ProjectPath is not null
            ? new ProjectFileReader().Read(Path.GetFullPath(options.ProjectPath)).CompileItems
            : new SolutionProjectReader().Read(Path.GetFullPath(options.SolutionPath!)).SelectMany(project => project.CompileItems);

        return new SourceFileSelector().Select(files, root, options.Paths, configuration);
    }

    private static bool ShouldInferTestProjects(Options options) =>
        options.ChangedOnly
        && options.TestProjects.Count == 0
        && options.CoveragePath is null
        && !options.SkipTests
        && options.TestCommand is null;

    private static IReadOnlyList<ProjectSourceInfo> FindProjectScope(
        string root,
        Options options,
        IReadOnlyList<string> selectedSourceFiles)
    {
        if (options.SolutionPath is not null)
        {
            return new SolutionProjectReader().Read(Path.GetFullPath(options.SolutionPath));
        }

        var targetProjectPath = options.ProjectPath is null ? null : Path.GetFullPath(options.ProjectPath);
        var currentDirectory = new DirectoryInfo(root);
        while (currentDirectory is not null)
        {
            var solutions = Directory.EnumerateFiles(currentDirectory.FullName, "*.sln")
                .Concat(Directory.EnumerateFiles(currentDirectory.FullName, "*.slnx"))
                .Select(path => new SolutionProjectReader().Read(path))
                .Where(projects => targetProjectPath is null
                    ? projects.Any(project => project.CompileItems.Any(selectedSourceFiles.Contains))
                    : projects.Any(project => PathComparer.Instance.Equals(project.ProjectPath, targetProjectPath)))
                .ToArray();

            if (solutions.Length > 1)
            {
                throw new InvalidOperationException(
                    $"Multiple solutions containing the selected project were found under '{currentDirectory.FullName}'. Specify --solution to choose one.");
            }

            if (solutions.Length == 1)
            {
                return solutions[0];
            }

            currentDirectory = currentDirectory.Parent;
        }

        throw new InvalidOperationException(
            "Could not find a solution containing the selected source project. Specify --solution or --test-project explicitly; no tests were run.");
    }

    private static IReadOnlyList<string> ResolveTestProjects(IReadOnlyList<string> projectPaths, string currentDirectory)
    {
        var resolvedPaths = projectPaths
            .Select(path => Path.GetFullPath(path, currentDirectory))
            .Distinct(PathComparer.Instance)
            .ToArray();

        foreach (var projectPath in resolvedPaths)
        {
            if (!Path.GetExtension(projectPath).Equals(".csproj", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException($"Test project must be a .csproj file: {projectPath}");
            }

            if (!File.Exists(projectPath))
            {
                throw new FileNotFoundException($"Test project was not found: {projectPath}", projectPath);
            }
        }

        return resolvedPaths;
    }

    private static void WritePlan(
        string root,
        IReadOnlyList<string> files,
        IReadOnlyList<string> testProjects,
        Options options,
        IReadOnlyList<InferredTestProject> inferredTestProjects)
    {
        Console.WriteLine("Execution plan (preview only)");
        Console.WriteLine($"Analysis root: {root}");
        Console.WriteLine($"Source files: {files.Count}");
        foreach (var file in files)
        {
            Console.WriteLine($"  {Path.GetRelativePath(root, file)}");
        }

        var metrics = new CSharpAnalyzer().Analyze(files, coverage: null);
        Console.WriteLine($"Executable units in selected files: {metrics.Count}");
        foreach (var metric in metrics)
        {
            Console.WriteLine($"  {Path.GetRelativePath(root, metric.File)}:{metric.Line} {metric.Method} (CC={metric.Complexity})");
        }

        var runsTests = options.CoveragePath is null && !options.SkipTests;
        if (runsTests)
        {
            Console.WriteLine($"Results cleanup: an existing {Path.Combine(root, CoverageFileLocator.DefaultResultsDirectoryName)} directory will be deleted before the test run.");
        }

        if (options.CoveragePath is not null)
        {
            Console.WriteLine($"Tests: not run; use Cobertura report {Path.GetFullPath(options.CoveragePath)}");
        }
        else if (options.SkipTests)
        {
            Console.WriteLine("Tests: skipped (--skip-tests); coverage and CRAP scores will be N/A without --coverage.");
        }
        else if (testProjects.Count > 0)
        {
            Console.WriteLine($"Tests: full test suite in {testProjects.Count} selected project(s); no test filter is applied.");
            foreach (var inferredProject in inferredTestProjects)
            {
                var referencedProjects = string.Join(", ", inferredProject.ReferencedSourceProjects.Select(Path.GetFileName));
                Console.WriteLine($"  Inferred: {Path.GetRelativePath(root, inferredProject.ProjectPath)} references (directly or transitively) changed source project(s): {referencedProjects}");
            }

            var resultsDirectory = Path.Combine(root, CoverageFileLocator.DefaultResultsDirectoryName);
            for (var index = 0; index < testProjects.Count; index++)
            {
                var projectResultsDirectory = Path.Combine(resultsDirectory, $"project-{index + 1:D3}");
                Console.WriteLine($"  {DotnetTestRunner.FormatProjectCommand(testProjects[index], projectResultsDirectory)}");
            }
        }
        else if (options.TestCommand is not null)
        {
            Console.WriteLine($"Tests: custom command from {root}");
            Console.WriteLine($"  {options.TestCommand}");
        }
        else
        {
            Console.WriteLine($"Tests: default command from {root}; it may run all tests found at that root.");
            Console.WriteLine($"  {DotnetTestRunner.DefaultTestCommand}");
        }

        if (options.BaselinePath is not null)
        {
            Console.WriteLine($"Baseline comparison: not performed in preview ({options.BaselinePath}).");
        }

        Console.WriteLine("No tests were run, no coverage was collected, no CRAP scores were calculated, and no baseline or report files were written by this preview.");
        if (options.ChangedOnly)
        {
            Console.WriteLine("Note: --changed selects whole source files, not only edited methods or lines.");
        }
    }

    private static void PrintHelp()
    {
        Console.WriteLine("Usage: crap4csharp [paths] [options]");
        Console.WriteLine();
        Console.WriteLine("Analyzes C# methods using CRAP = CC² × (1 - coverage)³ + CC.");
        Console.WriteLine();
        Console.WriteLine("Options:");
        Console.WriteLine("  --project <file>       Use a .csproj file to select the analysis root");
        Console.WriteLine("  --solution <file>      Use a .sln or .slnx file to select the analysis root");
        Console.WriteLine("  --config <file>        Use an explicit .crap4csharp.json file");
        Console.WriteLine("  --coverage <file>       Use an existing Cobertura XML report");
        Console.WriteLine("  --changed               Analyze changed C# files in the current Git worktree");
        Console.WriteLine("  --test-project <file>   Run this test project for coverage (repeatable)");
        Console.WriteLine("                          Without it, --changed infers test projects from the solution graph");
        Console.WriteLine("  --plan                  Preview selected source units and test commands without running them");
        Console.WriteLine("  --skip-tests            Do not run dotnet test; coverage is optional");
        Console.WriteLine("  --test-command <value>  Run a custom test command before analysis");
        Console.WriteLine("  --threshold <number>    Fail if any score exceeds this value (default: 30)");
        Console.WriteLine("  --top <count>           Show only the first N results after sorting");
        Console.WriteLine("  --min-score <number>    Show only results at or above this CRAP score");
        Console.WriteLine("  --sort <field>          Sort by score, complexity, coverage, or location");
        Console.WriteLine("  --relative-paths        Show report paths relative to the analysis root");
        Console.WriteLine("  --baseline <file>       Compare results with a saved baseline");
        Console.WriteLine("  --update-baseline       Save results (default: .crap4csharp-baseline.json)");
        Console.WriteLine("  --format <table|json>   Select report format (default: table)");
        Console.WriteLine("  --examples              Show common command examples");
        Console.WriteLine("  --guide                 Show the full workflow and limitations");
        Console.WriteLine("  --help                  Show this help");
        Console.WriteLine();
        Console.WriteLine("Use 'crap4csharp --examples' for recipes or 'crap4csharp --guide' for the full guide.");
    }

    private sealed class Options
    {
        public string? CoveragePath { get; private set; }
        public string? ProjectPath { get; private set; }
        public string? SolutionPath { get; private set; }
        public string? ConfigPath { get; private set; }
        public bool SkipTests { get; private set; }
        public bool ChangedOnly { get; private set; }
        public bool PreviewPlan { get; private set; }
        public bool ShowExamples { get; private set; }
        public bool ShowGuide { get; private set; }
        public string? TestCommand { get; private set; }
        public string? BaselinePath { get; private set; }
        public bool UpdateBaseline { get; private set; }
        public double Threshold { get; private set; } = 30;
        public int? Top { get; private set; }
        public double? MinimumScore { get; private set; }
        public ReportSortOrder Sort { get; private set; } = ReportSortOrder.Score;
        public bool RelativePaths { get; private set; }
        public OutputFormat Format { get; private set; } = OutputFormat.Table;
        public bool ShowHelp { get; private set; }
        public List<string> Paths { get; } = [];
        public List<string> TestProjects { get; } = [];

        public static Options Parse(string[] args)
        {
            var options = new Options();
            for (var index = 0; index < args.Length; index++)
            {
                switch (args[index])
                {
                    case "--help":
                    case "-h":
                        options.ShowHelp = true;
                        break;
                    case "--skip-tests":
                        options.SkipTests = true;
                        break;
                    case "--changed":
                        options.ChangedOnly = true;
                        break;
                    case "--plan":
                        options.PreviewPlan = true;
                        break;
                    case "--examples":
                        options.ShowExamples = true;
                        break;
                    case "--guide":
                        options.ShowGuide = true;
                        break;
                    case "--project":
                        options.ProjectPath = NextValue(args, ref index, "--project");
                        break;
                    case "--solution":
                        options.SolutionPath = NextValue(args, ref index, "--solution");
                        break;
                    case "--config":
                        options.ConfigPath = NextValue(args, ref index, "--config");
                        break;
                    case "--coverage":
                        options.CoveragePath = NextValue(args, ref index, "--coverage");
                        break;
                    case "--test-command":
                        options.TestCommand = NextValue(args, ref index, "--test-command");
                        break;
                    case "--test-project":
                        options.TestProjects.Add(NextValue(args, ref index, "--test-project"));
                        break;
                    case "--baseline":
                        options.BaselinePath = NextValue(args, ref index, "--baseline");
                        break;
                    case "--update-baseline":
                        options.UpdateBaseline = true;
                        break;
                    case "--threshold":
                        if (!double.TryParse(NextValue(args, ref index, "--threshold"), NumberStyles.Float, CultureInfo.InvariantCulture, out var threshold) || !double.IsFinite(threshold) || threshold < 0)
                        {
                            throw new ArgumentException("--threshold must be a non-negative number.");
                        }

                        options.Threshold = threshold;
                        break;
                    case "--top":
                        if (!int.TryParse(NextValue(args, ref index, "--top"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var top) || top <= 0)
                        {
                            throw new ArgumentException("--top must be a positive integer.");
                        }

                        options.Top = top;
                        break;
                    case "--min-score":
                        if (!double.TryParse(NextValue(args, ref index, "--min-score"), NumberStyles.Float, CultureInfo.InvariantCulture, out var minimumScore) || !double.IsFinite(minimumScore) || minimumScore < 0)
                        {
                            throw new ArgumentException("--min-score must be a non-negative number.");
                        }

                        options.MinimumScore = minimumScore;
                        break;
                    case "--sort":
                        var sort = NextValue(args, ref index, "--sort");
                        options.Sort = sort.ToLowerInvariant() switch
                        {
                            "score" => ReportSortOrder.Score,
                            "complexity" => ReportSortOrder.Complexity,
                            "coverage" => ReportSortOrder.Coverage,
                            "location" => ReportSortOrder.Location,
                            _ => throw new ArgumentException("--sort must be 'score', 'complexity', 'coverage', or 'location'.")
                        };
                        break;
                    case "--relative-paths":
                        options.RelativePaths = true;
                        break;
                    case "--format":
                        var format = NextValue(args, ref index, "--format");
                        options.Format = format.Equals("json", StringComparison.OrdinalIgnoreCase) ? OutputFormat.Json
                            : format.Equals("table", StringComparison.OrdinalIgnoreCase) ? OutputFormat.Table
                            : throw new ArgumentException("--format must be 'table' or 'json'.");
                        break;
                    default:
                        if (args[index].StartsWith("-", StringComparison.Ordinal))
                        {
                            throw new ArgumentException($"Unknown option '{args[index]}'.");
                        }

                        options.Paths.Add(args[index]);
                        break;
                }
            }

            if (options.ProjectPath is not null && options.SolutionPath is not null)
            {
                throw new ArgumentException("--project and --solution cannot be used together.");
            }

            if (options.TestProjects.Count > 0 && options.SkipTests)
            {
                throw new ArgumentException("--test-project cannot be used with --skip-tests.");
            }

            if (options.TestProjects.Count > 0 && options.TestCommand is not null)
            {
                throw new ArgumentException("--test-project cannot be used with --test-command.");
            }

            if (options.TestProjects.Count > 0 && options.CoveragePath is not null)
            {
                throw new ArgumentException("--test-project cannot be used with --coverage.");
            }

            if (options.UpdateBaseline && options.ChangedOnly)
            {
                throw new ArgumentException("--update-baseline cannot be used with --changed because it would replace the baseline with partial results.");
            }

            if (options.UpdateBaseline && options.PreviewPlan)
            {
                throw new ArgumentException("--update-baseline cannot be used with --plan because preview mode does not write baselines.");
            }

            return options;
        }

        private static string NextValue(string[] args, ref int index, string option)
        {
            if (++index >= args.Length || string.IsNullOrWhiteSpace(args[index]))
            {
                throw new ArgumentException($"{option} requires a value.");
            }

            return args[index];
        }
    }
}

public enum OutputFormat
{
    Table,
    Json
}









