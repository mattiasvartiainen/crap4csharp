using System.Diagnostics;
using Crap4CSharp;

namespace Crap4CSharp.Tests;

public class DotnetTestRunnerTests
{
    [Fact]
    public async Task BuildsArgumentListForEachSelectedProject()
    {
        using var fixture = DirectoryFixture.Create();
        var firstProject = Path.Combine(fixture.Path, "First Project.Tests.csproj");
        var secondProject = Path.Combine(fixture.Path, "Second.Tests.csproj");
        var resultsDirectory = Path.Combine(fixture.Path, "results");
        var processStarts = new List<ProcessStartInfo>();
        var runner = new DotnetTestRunner((startInfo, _) =>
        {
            processStarts.Add(startInfo);
            return Task.FromResult(0);
        });

        await runner.RunProjectsAsync(fixture.Path, [firstProject, secondProject], resultsDirectory);

        Assert.Equal(2, processStarts.Count);
        Assert.Equal("dotnet", processStarts[0].FileName);
        Assert.False(processStarts[0].UseShellExecute);
        Assert.Equal(fixture.Path, processStarts[0].WorkingDirectory);
        Assert.Equal(
            ["test", firstProject, "--collect", "XPlat Code Coverage", "--results-directory", Path.Combine(resultsDirectory, "project-001")],
            processStarts[0].ArgumentList);
        Assert.Equal(secondProject, processStarts[1].ArgumentList[1]);
    }

    [Fact]
    public async Task RunProjectsAsync_ReportsTheFailingProjectAndStops()
    {
        using var fixture = DirectoryFixture.Create();
        var firstProject = Path.Combine(fixture.Path, "First.Tests.csproj");
        var failingProject = Path.Combine(fixture.Path, "Failing.Tests.csproj");
        var processStarts = new List<ProcessStartInfo>();
        var runner = new DotnetTestRunner((startInfo, _) =>
        {
            processStarts.Add(startInfo);
            return Task.FromResult(startInfo.ArgumentList[1] == failingProject ? 9 : 0);
        });

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            runner.RunProjectsAsync(fixture.Path, [firstProject, failingProject], Path.Combine(fixture.Path, "results")));

        Assert.Contains(failingProject, exception.Message);
        Assert.Contains("exit code 9", exception.Message);
        Assert.Equal(2, processStarts.Count);
    }
}
