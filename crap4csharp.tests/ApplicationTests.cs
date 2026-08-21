using Crap4CSharp;

namespace Crap4CSharp.Tests;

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
            Assert.DoesNotContain("Error:", error.ToString());
        }
        finally
        {
            Console.SetOut(originalOutput);
            Console.SetError(originalError);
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

