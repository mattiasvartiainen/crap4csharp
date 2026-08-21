using Crap4CSharp;

namespace Crap4CSharp.Tests;

public class CoverageInfrastructureTests
{
    [Fact]
    public void CoberturaCoverageReader_ReadsCoverageWithoutRunningTests()
    {
        using var fixture = SourceFixture.Create("src/Sample.cs", "public class Sample { }");
        using var coverage = CoberturaFixture.Create(fixture.FilePath, """
            <line number="1" hits="1" />
            <line number="2" hits="0" />
            <line number="3" hits="1" />
            """);

        var data = new CoberturaCoverageReader().Read(coverage.FilePath);

        Assert.Equal(2d / 3d, data.GetCoverage(fixture.FilePath, 1, 3));
    }

    [Fact]
    public async Task DotnetTestRunner_CompletesForSuccessfulCommand()
    {
        await new DotnetTestRunner().RunAsync(Directory.GetCurrentDirectory(), "exit 0");
    }

    [Fact]
    public async Task DotnetTestRunner_ThrowsWhenCommandFails()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new DotnetTestRunner().RunAsync(Directory.GetCurrentDirectory(), "exit 7"));

        Assert.Contains("exit code 7", exception.Message);
    }
}
