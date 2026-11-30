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

        var metrics = new CSharpAnalyzer().Analyze([fixture.FilePath], coverage: null);

        Assert.Equal(2, metrics.Count);
        Assert.Equal(1, Assert.Single(metrics, metric => metric.Method == "Outer").Complexity);
        Assert.Equal(2, Assert.Single(metrics, metric => metric.Method == "Outer.Local").Complexity);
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

        var metrics = new CSharpAnalyzer().Analyze([fixture.FilePath], coverage: null);

        Assert.Equal(2, metrics.Count);
        Assert.Equal(1, Assert.Single(metrics, metric => metric.Method == "Outer").Complexity);
        var lambda = Assert.Single(metrics, metric => metric.Method.StartsWith("Outer.<lambda@", StringComparison.Ordinal));
        Assert.Equal(3, lambda.Complexity);
    }

    [Fact]
    public void Analyze_ReportsLocalFunctionsLambdasAndAnonymousMethodsAsSeparateUnits()
    {
        using var fixture = SourceFixture.Create("NestedUnits.cs", """
            using System;

            public static class Sample
            {
                public static int Outer(int input)
                {
                    int Local(int value)
                    {
                        int Inner(int innerValue) => innerValue > 0 ? 1 : 0;

                        if (value > 0 && value < 10)
                        {
                            return Inner(value);
                        }

                        return 0;
                    }

                    Func<int, int> simple = value => value > 0 ? 1 : 0;
                    Func<int, int> parenthesized = (int value) =>
                    {
                        if (value > 0)
                        {
                            return 1;
                        }

                        return 0;
                    };
                    Func<int, int> anonymous = delegate (int value)
                    {
                        if (value > 0)
                        {
                            return 1;
                        }

                        return 0;
                    };
                    Func<int, int> nested = value =>
                    {
                        Func<int, int> inner = innerValue => innerValue > 0 ? 1 : 0;
                        return inner(value);
                    };

                    return Local(input) + simple(input) + parenthesized(input) + anonymous(input) + nested(input);
                }
            }
            """);

        var metrics = new CSharpAnalyzer().Analyze([fixture.FilePath], coverage: null);

        Assert.Equal(8, metrics.Count);
        Assert.Equal(1, Assert.Single(metrics, metric => metric.Method == "Outer").Complexity);
        Assert.Equal(3, Assert.Single(metrics, metric => metric.Method == "Outer.Local").Complexity);
        Assert.Equal(2, Assert.Single(metrics, metric => metric.Method == "Outer.Local.Inner").Complexity);
        Assert.Equal(4, metrics.Count(metric => metric.Method.StartsWith("Outer.<lambda@", StringComparison.Ordinal)));
        Assert.Contains(metrics, metric => metric.Method.StartsWith("Outer.<anonymous@", StringComparison.Ordinal) && metric.Complexity == 2);
        Assert.Contains(metrics, metric => metric.Method.Contains(">.<lambda@", StringComparison.Ordinal) && metric.Complexity == 2);
    }

    [Fact]
    public void Analyze_AssignsSharedCoverageLinesToTheInnermostExecutable()
    {
        using var fixture = SourceFixture.Create("NestedCoverage.cs", """
            using System;

            public static class Sample
            {
                public static int Outer(int input)
                {
                    Func<int, bool> predicate = value => value > 0 && value < 10;
                    if (predicate(input))
                    {
                        return 1;
                    }

                    return 0;
                }
            }
            """);
        using var cobertura = CoberturaFixture.Create(fixture.FilePath, """
            <line number="7" hits="0" />
            <line number="8" hits="1" />
            <line number="10" hits="0" />
            <line number="13" hits="1" />
            """);
        var coverage = new CoberturaCoverageReader().Read(cobertura.FilePath);

        var metrics = new CSharpAnalyzer().Analyze([fixture.FilePath], coverage);

        var outer = Assert.Single(metrics, metric => metric.Method == "Outer");
        var lambda = Assert.Single(metrics, metric => metric.Method.StartsWith("Outer.<lambda@", StringComparison.Ordinal));
        Assert.Equal(2d / 3d, outer.Coverage);
        Assert.Equal(0d, lambda.Coverage);
    }

    [Fact]
    public void Analyze_AssignsSharedSiblingCoverageLineToFirstExecutable()
    {
        using var fixture = SourceFixture.Create("SiblingCoverage.cs", """
            using System;
            public static class Sample { public static int Outer() { Func<int, int> first = value => value > 0 ? 1 : 0; Func<int, int> second = value => value > 1 && value < 10 ? 1 : 0; return first(1) + second(1); } }
            """);
        using var cobertura = CoberturaFixture.Create(fixture.FilePath, "<line number=\"2\" hits=\"1\" />");
        var coverage = new CoberturaCoverageReader().Read(cobertura.FilePath);

        var metrics = new CSharpAnalyzer().Analyze([fixture.FilePath], coverage);

        var first = Assert.Single(metrics, metric => metric.Method.StartsWith("Outer.<lambda@2:", StringComparison.Ordinal) && metric.Complexity == 2);
        var second = Assert.Single(metrics, metric => metric.Method.StartsWith("Outer.<lambda@2:", StringComparison.Ordinal) && metric.Complexity == 3);
        Assert.Equal(1d, first.Coverage);
        Assert.Null(second.Coverage);
    }
}
