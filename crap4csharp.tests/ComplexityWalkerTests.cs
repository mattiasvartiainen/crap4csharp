using Crap4CSharp;

namespace Crap4CSharp.Tests;

public class ComplexityWalkerTests
{
    public static IEnumerable<object[]> DecisionPointCases =>
    [
        ["public static int Measure(bool value) { if (value) return 1; return 0; }", 2],
        ["public static int Measure(int value) { for (var index = 0; index < value; index++) { } return value; }", 2],
        ["public static int Measure(int[] values) { foreach (var value in values) { } return values.Length; }", 2],
        ["public static int Measure(bool value) { while (value) { value = false; } return 0; }", 2],
        ["public static int Measure(bool value) { do { value = false; } while (value); return 0; }", 2],
        ["public static int Measure() { try { return 1; } catch { return 0; } }", 2],
        ["public static int Measure(bool value) => value ? 1 : 0;", 2],
        ["public static int Measure(int value) { switch (value) { case 1: return 1; case 2: return 2; default: return 0; } }", 3],
        ["public static int Measure(int value) => value switch { 1 => 1, _ => 0 };", 3],
        ["public static int Measure(bool left, bool right) => left && right ? 1 : 0;", 3],
        ["public static int Measure(bool left, bool right) => left || right ? 1 : 0;", 3],
        ["public static string Measure(string? value) => value ?? \"fallback\";", 2],
        ["public static string Measure(string? value) { value ??= \"fallback\"; return value; }", 2],
        ["public static int Measure(int value) { if (value is > 0 and < 10) return value; return 0; }", 3],
        ["public static int Measure(int value) { if (value is > 10 or < 0) return value; return 0; }", 3],
        ["public static int Measure(int? value) { if (value is not null) return value.Value; return 0; }", 2],
        ["public static int Measure(string value) { if (value is { Length: > 0 }) return value.Length; return 0; }", 2],
        ["public static int Measure(int value) { switch (value) { case 1 when value > 0: return 1; default: return 0; } }", 3],
        ["public static int Measure() { try { return 1; } catch when (DateTime.Now.Ticks > 0) { return 0; } }", 3]
    ];

    [Theory]
    [MemberData(nameof(DecisionPointCases))]
    public void Analyze_CalculatesEachDecisionPoint(string methodSource, int expectedComplexity)
    {
        using var fixture = SourceFixture.Create("DecisionPoint.cs", $"public static class Sample {{ {methodSource} }}");

        var metric = Assert.Single(new CSharpAnalyzer().Analyze([fixture.FilePath], coverage: null));

        Assert.Equal(expectedComplexity, metric.Complexity);
    }

    [Fact]
    public void Analyze_DoesNotCountLocalFunctionBodyInContainingMethod()
    {
        using var fixture = SourceFixture.Create("LocalFunction.cs", """
            public static class Sample
            {
                public static int Outer(bool value)
                {
                    int Local(bool localValue)
                    {
                        if (localValue)
                        {
                            return 1;
                        }

                        return 0;
                    }

                    return Local(value);
                }
            }
            """);

        var metric = Assert.Single(new CSharpAnalyzer().Analyze([fixture.FilePath], coverage: null));

        Assert.Equal("Outer", metric.Method);
        Assert.Equal(1, metric.Complexity);
    }

    [Fact]
    public void Analyze_DoesNotCountLambdaBodyInContainingMethod()
    {
        using var fixture = SourceFixture.Create("Lambda.cs", """
            using System;
            using System.Linq;

            public static class Sample
            {
                public static int Outer(int[] values)
                {
                    Func<int, bool> predicate = value => value > 0 && value < 10 ? true : false;
                    return values.Count(predicate);
                }
            }
            """);

        var metric = Assert.Single(new CSharpAnalyzer().Analyze([fixture.FilePath], coverage: null));

        Assert.Equal("Outer", metric.Method);
        Assert.Equal(1, metric.Complexity);
    }
}
