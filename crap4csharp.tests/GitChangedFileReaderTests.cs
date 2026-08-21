using System.Diagnostics;
using Crap4CSharp;

namespace Crap4CSharp.Tests;

public class GitChangedFileReaderTests
{
    [Fact]
    public async Task Read_IncludesStagedUnstagedAndUntrackedCsFilesButIgnoresDeletedAndNonCsFiles()
    {
        using var fixture = GitRepositoryFixture.Create();
        await InitializeRepositoryAsync(fixture.Path, new Dictionary<string, string>
        {
            ["Staged.cs"] = "public class Staged { }",
            ["Unstaged.cs"] = "public class Unstaged { }",
            ["Deleted.cs"] = "public class Deleted { }",
            [".gitignore"] = "Ignored.cs"
        });

        File.WriteAllText(Path.Combine(fixture.Path, "Staged.cs"), "public class Staged { public int Value => 1; }");
        await RunGitAsync(fixture.Path, "add", "Staged.cs");
        File.WriteAllText(Path.Combine(fixture.Path, "Unstaged.cs"), "public class Unstaged { public int Value => 1; }");
        File.Delete(Path.Combine(fixture.Path, "Deleted.cs"));
        File.WriteAllText(Path.Combine(fixture.Path, "Untracked File.cs"), "public class Untracked { }");
        File.WriteAllText(Path.Combine(fixture.Path, "notes.txt"), "not source");
        File.WriteAllText(Path.Combine(fixture.Path, "Ignored.cs"), "public class Ignored { }");

        var changedFiles = await new GitChangedFileReader().ReadAsync(fixture.Path);

        Assert.Contains(Path.Combine(fixture.Path, "Staged.cs"), changedFiles);
        Assert.Contains(Path.Combine(fixture.Path, "Unstaged.cs"), changedFiles);
        Assert.Contains(Path.Combine(fixture.Path, "Untracked File.cs"), changedFiles);
        Assert.DoesNotContain(Path.Combine(fixture.Path, "Deleted.cs"), changedFiles);
        Assert.DoesNotContain(Path.Combine(fixture.Path, "notes.txt"), changedFiles);
        Assert.DoesNotContain(Path.Combine(fixture.Path, "Ignored.cs"), changedFiles);
    }

    [Fact]
    public async Task Read_UsesRenameDestination()
    {
        using var fixture = GitRepositoryFixture.Create();
        await InitializeRepositoryAsync(fixture.Path, new Dictionary<string, string>
        {
            ["Before.cs"] = "public class Before { public int Value => 1; }"
        });
        await RunGitAsync(fixture.Path, "mv", "Before.cs", "After.cs");

        var changedFiles = await new GitChangedFileReader().ReadAsync(fixture.Path);

        Assert.Contains(Path.Combine(fixture.Path, "After.cs"), changedFiles);
        Assert.DoesNotContain(Path.Combine(fixture.Path, "Before.cs"), changedFiles);
    }

    [Fact]
    public async Task Read_ThrowsWhenDirectoryIsOutsideGitRepository()
    {
        using var fixture = GitRepositoryFixture.Create();

        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            new GitChangedFileReader().ReadAsync(fixture.Path));

        Assert.Contains("Git working tree", exception.Message);
    }

    private static async Task InitializeRepositoryAsync(string root, IReadOnlyDictionary<string, string> files)
    {
        await RunGitAsync(root, "init", "--quiet");
        await RunGitAsync(root, "config", "user.email", "crap4csharp-tests@example.invalid");
        await RunGitAsync(root, "config", "user.name", "crap4csharp tests");
        await RunGitAsync(root, "config", "commit.gpgsign", "false");
        foreach (var (relativePath, content) in files)
        {
            File.WriteAllText(Path.Combine(root, relativePath), content);
        }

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
}

internal sealed class GitRepositoryFixture : IDisposable
{
    private GitRepositoryFixture(string path) => Path = path;

    public string Path { get; }

    public static GitRepositoryFixture Create()
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "crap4csharp-git-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return new GitRepositoryFixture(path);
    }

    public void Dispose()
    {
        if (!Directory.Exists(Path))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(Path, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(Path, recursive: true);
    }
}
