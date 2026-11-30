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
            IReadOnlyList<string>? files = null;
            if (options.ChangedOnly)
            {
                files = FindSourceFiles(root, options, configuration);
                var changedFiles = await new GitChangedFileReader().ReadAsync(root);
                files = new ChangedSourceSelector().Select(files, changedFiles);
            }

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

            files ??= FindSourceFiles(root, options, configuration);

            var coverageReader = new CoberturaCoverageReader();
            var coverage = coveragePath is not null
                ? coverageReader.Read(Path.GetFullPath(coveragePath), root)
                : generatedCoveragePaths.Count > 0
                    ? coverageReader.Read(generatedCoveragePaths, root)
                    : null;
            var metrics = new CSharpAnalyzer().Analyze(files, coverage);
            if (options.Format == OutputFormat.Json)
            {
                ReportWriter.WriteJson(metrics);
            }
            else
            {
                ReportWriter.WriteTable(metrics);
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
        Console.WriteLine("  --skip-tests            Do not run dotnet test; coverage is optional");
        Console.WriteLine("  --test-command <value>  Run a custom test command before analysis");
        Console.WriteLine("  --threshold <number>    Fail if any score exceeds this value (default: 30)");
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
        public bool ShowExamples { get; private set; }
        public bool ShowGuide { get; private set; }
        public string? TestCommand { get; private set; }
        public double Threshold { get; private set; } = 30;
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
                    case "--threshold":
                        if (!double.TryParse(NextValue(args, ref index, "--threshold"), NumberStyles.Float, CultureInfo.InvariantCulture, out var threshold) || threshold < 0)
                        {
                            throw new ArgumentException("--threshold must be a non-negative number.");
                        }

                        options.Threshold = threshold;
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









