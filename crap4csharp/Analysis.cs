using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Runtime.ExceptionServices;

namespace Crap4CSharp;

public sealed record MethodMetric(string File, string Method, int Line, int Complexity, double? Coverage, double? CrapScore)
{
    public string CoverageDisplay => Coverage is { } coverage ? $"{coverage:P1}" : "N/A";
    public string CrapScoreDisplay => CrapScore is { } score ? $"{score:F2}" : "N/A";
}

public static class CrapCalculator
{
    public static double? Calculate(int complexity, double? coverage)
    {
        if (coverage is null)
        {
            return null;
        }

        var uncovered = Math.Clamp(1 - coverage.Value, 0, 1);
        return complexity * complexity * Math.Pow(uncovered, 3) + complexity;
    }
}

public sealed class CSharpAnalyzer
{
    public IReadOnlyList<MethodMetric> Analyze(IEnumerable<string> sourceFiles, CoverageData? coverage)
    {
        try
        {
            var metrics = sourceFiles
                .AsParallel()
                .SelectMany(file => AnalyzeFile(file, coverage))
                .ToList();

            return
            [
                .. metrics.OrderBy(metric => metric.CrapScore is null)
                    .ThenByDescending(metric => metric.CrapScore ?? double.MinValue)
                    .ThenByDescending(metric => metric.Complexity)
                    .ThenBy(metric => metric.File, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(metric => metric.Line)
            ];
        }
        catch (AggregateException exception)
        {
            var inner = exception.Flatten().InnerExceptions[0];
            ExceptionDispatchInfo.Capture(inner).Throw();
            throw;
        }
    }

    private static IEnumerable<MethodMetric> AnalyzeFile(string file, CoverageData? coverage)
    {
        var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(file), path: Path.GetFullPath(file));
        var metrics = new List<MethodMetric>();
        foreach (var method in tree.GetRoot().DescendantNodes().OfType<BaseMethodDeclarationSyntax>())
        {
            if (method is ConstructorDeclarationSyntax constructor && constructor.Body is null && constructor.ExpressionBody is null)
            {
                continue;
            }

            var span = tree.GetLineSpan(method.Span);
            var startLine = span.StartLinePosition.Line + 1;
            var endLine = span.EndLinePosition.Line + 1;
            var complexity = CalculateComplexity(method);
            var methodCoverage = coverage?.GetCoverage(file, startLine, endLine);
            metrics.Add(new MethodMetric(file, GetMethodName(method), startLine, complexity, methodCoverage, CrapCalculator.Calculate(complexity, methodCoverage)));
        }

        return metrics;
    }

    private static string GetMethodName(BaseMethodDeclarationSyntax method) => method switch
    {
        MethodDeclarationSyntax declaration => declaration.Identifier.ValueText,
        ConstructorDeclarationSyntax declaration => declaration.Identifier.ValueText,
        DestructorDeclarationSyntax declaration => $"~{declaration.Identifier.ValueText}",
        OperatorDeclarationSyntax declaration => $"operator {declaration.OperatorToken.ValueText}",
        ConversionOperatorDeclarationSyntax declaration => $"operator {declaration.Type}",
        _ => method.Kind().ToString()
    };

    private static int CalculateComplexity(BaseMethodDeclarationSyntax method)
    {
        var body = (SyntaxNode?)method.Body ?? method.ExpressionBody;
        if (body is null)
        {
            return 1;
        }

        var walker = new ComplexityWalker();
        walker.Visit(body);
        return walker.Complexity;
    }
}
