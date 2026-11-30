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
            Assert.Contains("does not automatically retain or compare baseline reports", output.ToString());
            Assert.DoesNotContain("##", output.ToString());
        }
        finally
        {
            Console.SetOut(originalOutput);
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

