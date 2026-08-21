using Crap4CSharp;

namespace Crap4CSharp.Tests;

public class CSharpAnalyzerTests
{
    [Fact]
    public void Analyze_CalculatesExpectedComplexityForCommonConstructs()
    {
        using var fixture = SourceFixture.Create("Complexity.cs", """
            public static class ComplexitySamples
            {
                public static int Plain() => 1;

                public static int If(bool condition)
                {
                    if (condition)
                    {
                        return 1;
                    }

                    return 0;
                }

                public static int Combined(bool first, bool second)
                {
                    return first && second ? 1 : 0;
                }

                public static int LoopAndCatch(int value)
                {
                    try
                    {
                        for (var index = 0; index < value; index++)
                        {
                            if (index > 2)
                            {
                                return index;
                            }
                        }
                    }
                    catch
                    {
                        return -1;
                    }

                    return 0;
                }

                public static int Switch(int value)
                {
                    switch (value)
                    {
                        case 1:
                            return 1;
                        case 2:
                            return 2;
                        default:
                            return 0;
                    }
                }

                public static int Coalesce(string? value) => value ?? "fallback";
            }
            """);

        var metrics = new CSharpAnalyzer().Analyze([fixture.FilePath], coverage: null);

        Assert.Equal(6, metrics.Count);
        Assert.Equal(1, Find(metrics, "Plain").Complexity);
        Assert.Equal(2, Find(metrics, "If").Complexity);
        Assert.Equal(3, Find(metrics, "Combined").Complexity);
        Assert.Equal(4, Find(metrics, "LoopAndCatch").Complexity);
        Assert.Equal(3, Find(metrics, "Switch").Complexity);
        Assert.Equal(2, Find(metrics, "Coalesce").Complexity);
    }

    [Fact]
    public void Analyze_IncludesConstructorsAndOperators()
    {
        using var fixture = SourceFixture.Create("Members.cs", """
            public sealed class Members
            {
                public Members(bool enabled)
                {
                    if (!enabled)
                    {
                        throw new System.ArgumentException();
                    }
                }

                public static Members operator +(Members left, Members right) => left;
            }
            """);

        var metrics = new CSharpAnalyzer().Analyze([fixture.FilePath], coverage: null);

        Assert.Contains(metrics, metric => metric.Method == "Members" && metric.Complexity == 2);
        Assert.Contains(metrics, metric => metric.Method == "operator +" && metric.Complexity == 1);
    }

    [Fact]
    public void Analyze_SortsMethodsByDescendingCrapScore()
    {
        using var fixture = SourceFixture.Create("Ordering.cs", """
            public static class Ordering
            {
                public static int Simple() => 1;

                public static int Risky(bool first, bool second)
                {
                    if (first && second)
                    {
                        return 1;
                    }

                    return 0;
                }
            }
            """);

        var metrics = new CSharpAnalyzer().Analyze([fixture.FilePath], coverage: null);

        Assert.Equal("Risky", metrics[0].Method);
        Assert.Equal("Simple", metrics[^1].Method);
    }

    [Fact]
    public void Analyze_RethrowsUnderlyingFileException()
    {
        using var fixture = SourceFixture.Create("Valid.cs", "public class Valid { public void Run() { } }");
        var missingFile = Path.Combine(Path.GetDirectoryName(fixture.FilePath)!, "Missing.cs");

        var exception = Assert.Throws<FileNotFoundException>(() =>
            new CSharpAnalyzer().Analyze([fixture.FilePath, missingFile], coverage: null));

        Assert.Equal(missingFile, exception.FileName);
    }

    private static MethodMetric Find(IEnumerable<MethodMetric> metrics, string methodName) =>
        Assert.Single(metrics, metric => metric.Method == methodName);
}


