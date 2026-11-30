using System.Diagnostics;

namespace Crap4CSharp;

public interface ITestRunner
{
    Task RunAsync(string root, string? command, CancellationToken cancellationToken = default);
    Task RunProjectsAsync(
        string root,
        IReadOnlyList<string> projectPaths,
        string resultsDirectory,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test runner does not support explicit test-project selection.");
}

public sealed class DotnetTestRunner(
    Func<ProcessStartInfo, CancellationToken, Task<int>>? processExecutor = null) : ITestRunner
{
    public const string DefaultTestCommand = "dotnet test --collect:\"XPlat Code Coverage\" --results-directory .crap4csharp-test-results";

    private readonly Func<ProcessStartInfo, CancellationToken, Task<int>> executeProcess = processExecutor ?? ExecuteProcessAsync;

    public async Task RunAsync(string root, string? command, CancellationToken cancellationToken = default)
    {
        var testCommand = command ?? DefaultTestCommand;
        await Console.Error.WriteLineAsync($"> {testCommand}");
        var startInfo = new ProcessStartInfo
        {
            FileName = OperatingSystem.IsWindows() ? "cmd.exe" : "/bin/sh",
            Arguments = OperatingSystem.IsWindows() ? $"/d /s /c \"{testCommand}\"" : $"-c \"{testCommand.Replace("\"", "\\\"")}\"",
            WorkingDirectory = root,
            UseShellExecute = false
        };
        var exitCode = await executeProcess(startInfo, cancellationToken);
        if (exitCode != 0)
        {
            throw new InvalidOperationException($"Test command failed with exit code {exitCode}.");
        }
    }

    public async Task RunProjectsAsync(
        string root,
        IReadOnlyList<string> projectPaths,
        string resultsDirectory,
        CancellationToken cancellationToken = default)
    {
        for (var index = 0; index < projectPaths.Count; index++)
        {
            var projectResultsDirectory = Path.Combine(resultsDirectory, $"project-{index + 1:D3}");
            Directory.CreateDirectory(projectResultsDirectory);

            var startInfo = new ProcessStartInfo
            {
                FileName = "dotnet",
                WorkingDirectory = root,
                UseShellExecute = false
            };
            startInfo.ArgumentList.Add("test");
            startInfo.ArgumentList.Add(projectPaths[index]);
            startInfo.ArgumentList.Add("--collect");
            startInfo.ArgumentList.Add("XPlat Code Coverage");
            startInfo.ArgumentList.Add("--results-directory");
            startInfo.ArgumentList.Add(projectResultsDirectory);

            await Console.Error.WriteLineAsync($"> {FormatProjectCommand(projectPaths[index], projectResultsDirectory)}");
            var exitCode = await executeProcess(startInfo, cancellationToken);
            if (exitCode != 0)
            {
                throw new InvalidOperationException($"Test project '{projectPaths[index]}' failed with exit code {exitCode}.");
            }
        }
    }

    public static string FormatProjectCommand(string projectPath, string resultsDirectory) =>
        $"dotnet test \"{projectPath}\" --collect \"XPlat Code Coverage\" --results-directory \"{resultsDirectory}\"";

    private static async Task<int> ExecuteProcessAsync(ProcessStartInfo startInfo, CancellationToken cancellationToken)
    {
        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Could not start process '{startInfo.FileName}'.");
        await process.WaitForExitAsync(cancellationToken);
        return process.ExitCode;
    }
}
