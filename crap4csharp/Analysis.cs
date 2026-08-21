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

            AddExecutableMetrics(file, method, GetBody(method), GetMethodName(method), coverage, metrics);
        }

        return metrics;
    }

    private static void AddExecutableMetrics(
        string file,
        SyntaxNode executable,
        SyntaxNode? body,
        string name,
        CoverageData? coverage,
        ICollection<MethodMetric> metrics,
        IReadOnlySet<int>? previouslyClaimedLines = null)
    {
        var nestedExecutables = FindNestedExecutables(body);
        var lineSpan = executable.SyntaxTree.GetLineSpan(executable.Span);
        var startLine = lineSpan.StartLinePosition.Line + 1;
        var endLine = lineSpan.EndLinePosition.Line + 1;
        var complexity = CalculateComplexity(body);
        var methodCoverage = coverage is null
            ? null
            : nestedExecutables.Count == 0 && previouslyClaimedLines is null
                ? coverage.GetCoverage(file, startLine, endLine)
                : coverage.GetCoverage(file, GetCoverageLines(startLine, endLine, nestedExecutables, previouslyClaimedLines));
        metrics.Add(new MethodMetric(file, name, startLine, complexity, methodCoverage, CrapCalculator.Calculate(complexity, methodCoverage)));

        if (nestedExecutables.Count == 0)
        {
            return;
        }

        var claimedLines = previouslyClaimedLines is null
            ? new HashSet<int>()
            : new HashSet<int>(previouslyClaimedLines);
        foreach (var nested in nestedExecutables)
        {
            var nestedName = $"{name}.{GetNestedExecutableName(nested)}";
            AddExecutableMetrics(
                file,
                nested,
                GetBody(nested),
                nestedName,
                coverage,
                metrics,
                claimedLines.Count == 0 ? null : claimedLines);
            AddLinesFromSpan(nested, claimedLines);
        }
    }

    private static HashSet<int> GetCoverageLines(
        int startLine,
        int endLine,
        IReadOnlyList<SyntaxNode> nestedExecutables,
        IReadOnlySet<int>? previouslyClaimedLines)
    {
        var coverageLines = Enumerable.Range(startLine, endLine - startLine + 1).ToHashSet();
        if (previouslyClaimedLines is not null)
        {
            coverageLines.ExceptWith(previouslyClaimedLines);
        }

        foreach (var nested in nestedExecutables)
        {
            RemoveLinesFromSpan(nested, coverageLines);
        }

        return coverageLines;
    }

    private static void AddLinesFromSpan(SyntaxNode node, ISet<int> lines)
    {
        var lineSpan = node.SyntaxTree.GetLineSpan(node.Span);
        var startLine = lineSpan.StartLinePosition.Line + 1;
        var endLine = lineSpan.EndLinePosition.Line + 1;
        for (var line = startLine; line <= endLine; line++)
        {
            lines.Add(line);
        }
    }

    private static void RemoveLinesFromSpan(SyntaxNode node, ISet<int> lines)
    {
        var lineSpan = node.SyntaxTree.GetLineSpan(node.Span);
        var startLine = lineSpan.StartLinePosition.Line + 1;
        var endLine = lineSpan.EndLinePosition.Line + 1;
        for (var line = startLine; line <= endLine; line++)
        {
            lines.Remove(line);
        }
    }

    private static IReadOnlyList<SyntaxNode> FindNestedExecutables(SyntaxNode? body)
    {
        if (body is null)
        {
            return [];
        }

        return body.DescendantNodes(ShouldDescendIntoNode)
            .Where(IsNestedExecutable)
            .ToArray();
    }

    private static bool ShouldDescendIntoNode(SyntaxNode node) => !IsNestedExecutable(node);

    private static bool IsNestedExecutable(SyntaxNode node) => node is
        LocalFunctionStatementSyntax or
        SimpleLambdaExpressionSyntax or
        ParenthesizedLambdaExpressionSyntax or
        AnonymousMethodExpressionSyntax;

    private static string GetNestedExecutableName(SyntaxNode executable)
    {
        if (executable is LocalFunctionStatementSyntax localFunction)
        {
            return localFunction.Identifier.ValueText;
        }

        var position = executable.SyntaxTree.GetLineSpan(executable.Span).StartLinePosition;
        var location = $"{position.Line + 1}:{position.Character + 1}";
        return executable switch
        {
            SimpleLambdaExpressionSyntax or ParenthesizedLambdaExpressionSyntax => $"<lambda@{location}>",
            AnonymousMethodExpressionSyntax => $"<anonymous@{location}>",
            _ => executable.Kind().ToString()
        };
    }

    private static SyntaxNode? GetBody(SyntaxNode executable) => executable switch
    {
        BaseMethodDeclarationSyntax method => method.Body ?? (SyntaxNode?)method.ExpressionBody?.Expression,
        LocalFunctionStatementSyntax localFunction => localFunction.Body ?? (SyntaxNode?)localFunction.ExpressionBody?.Expression,
        SimpleLambdaExpressionSyntax lambda => lambda.Body,
        ParenthesizedLambdaExpressionSyntax lambda => lambda.Body,
        AnonymousMethodExpressionSyntax anonymousMethod => anonymousMethod.Block,
        _ => null
    };

    private static string GetMethodName(BaseMethodDeclarationSyntax method) => method switch
    {
        MethodDeclarationSyntax declaration => declaration.Identifier.ValueText,
        ConstructorDeclarationSyntax declaration => declaration.Identifier.ValueText,
        DestructorDeclarationSyntax declaration => $"~{declaration.Identifier.ValueText}",
        OperatorDeclarationSyntax declaration => $"operator {declaration.OperatorToken.ValueText}",
        ConversionOperatorDeclarationSyntax declaration => $"operator {declaration.Type}",
        _ => method.Kind().ToString()
    };

    private static int CalculateComplexity(SyntaxNode? body)
    {
        if (body is null)
        {
            return 1;
        }

        var walker = new ComplexityWalker();
        walker.Visit(body);
        return walker.Complexity;
    }
}
