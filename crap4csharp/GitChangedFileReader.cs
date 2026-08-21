using System.Diagnostics;

namespace Crap4CSharp;

public sealed class GitChangedFileReader
{
    public async Task<IReadOnlyList<string>> ReadAsync(string root, CancellationToken cancellationToken = default)
    {
        var fullRoot = Path.GetFullPath(root);
        var repositoryRootOutput = await RunGitAsync(
            fullRoot,
            ["rev-parse", "--show-toplevel"],
            "--changed requires a directory inside a Git working tree.",
            cancellationToken);
        var repositoryRoot = repositoryRootOutput.Trim();
        if (repositoryRoot.Length == 0)
        {
            throw new ArgumentException("--changed requires a directory inside a Git working tree.", nameof(root));
        }

        var changedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var arguments in new[]
                 {
                     new[] { "diff", "--no-ext-diff", "--name-only", "-z", "--diff-filter=ACMRT", "--" },
                     new[] { "diff", "--cached", "--no-ext-diff", "--name-only", "-z", "--diff-filter=ACMRT", "--" },
                     new[] { "ls-files", "--others", "--exclude-standard", "-z", "--" }
                 })
        {
            var output = await RunGitAsync(repositoryRoot, arguments, "Could not read changed files from Git.", cancellationToken);
            foreach (var path in output.Split('\0', StringSplitOptions.RemoveEmptyEntries))
            {
                if (Path.GetExtension(path).Equals(".cs", StringComparison.OrdinalIgnoreCase))
                {
                    changedPaths.Add(Path.GetFullPath(path, repositoryRoot));
                }
            }
        }

        return changedPaths.OrderBy(path => path, PathComparer.Instance).ToArray();
    }

    private static async Task<string> RunGitAsync(
        string workingDirectory,
        IReadOnlyList<string> arguments,
        string failureMessage,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "git",
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add("-C");
        startInfo.ArgumentList.Add(workingDirectory);
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Could not start Git while resolving --changed files.");
        var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        var output = await outputTask;
        var error = await errorTask;
        if (process.ExitCode != 0)
        {
            var details = string.IsNullOrWhiteSpace(error) ? string.Empty : $" {error.Trim()}";
            throw new ArgumentException($"{failureMessage}{details}");
        }

        return output;
    }
}
