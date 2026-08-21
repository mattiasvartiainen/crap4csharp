using System.Diagnostics;

namespace Crap4CSharp;

public interface ITestRunner
{
    Task RunAsync(string root, string? command, CancellationToken cancellationToken = default);
}

public sealed class DotnetTestRunner : ITestRunner
{
    public async Task RunAsync(string root, string? command, CancellationToken cancellationToken = default)
    {
        var testCommand = command ?? "dotnet test --collect:\"XPlat Code Coverage\" --results-directory .crap4csharp-test-results";
        await Console.Error.WriteLineAsync($"> {testCommand}");
        using var process = new Process();
        process.StartInfo = new ProcessStartInfo
        {
            FileName = OperatingSystem.IsWindows() ? "cmd.exe" : "/bin/sh",
            Arguments = OperatingSystem.IsWindows() ? $"/d /s /c \"{testCommand}\"" : $"-c \"{testCommand.Replace("\"", "\\\"")}\"",
            WorkingDirectory = root,
            UseShellExecute = false
        };
        process.Start();
        await process.WaitForExitAsync(cancellationToken);
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"Test command failed with exit code {process.ExitCode}.");
        }
    }
}
