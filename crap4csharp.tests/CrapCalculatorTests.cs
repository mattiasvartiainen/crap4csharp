using Crap4CSharp;

namespace Crap4CSharp.Tests;

public class CrapCalculatorTests
{
    [Theory]
    [InlineData(1, 0, 2)]
    [InlineData(1, 1, 1)]
    [InlineData(2, 0, 6)]
    [InlineData(5, 0, 30)]
    [InlineData(10, 0, 110)]
    [InlineData(10, 0.5, 22.5)]
    [InlineData(10, 1, 10)]
    public void Calculate_UsesTheDocumentedFormula(int complexity, double coverage, double expected)
    {
        var result = CrapCalculator.Calculate(complexity, coverage);

        Assert.NotNull(result);
        Assert.Equal(expected, result.Value, precision: 10);
    }

    [Theory]
    [InlineData(-1, -2)]
    [InlineData(2, 3)]
    public void Calculate_ClampsCoverageToTheValidRange(double coverage, double equivalentCoverage)
    {
        var expected = CrapCalculator.Calculate(2, equivalentCoverage);
        var result = CrapCalculator.Calculate(2, coverage);

        Assert.NotNull(expected);
        Assert.NotNull(result);
        Assert.Equal(expected.Value, result.Value, precision: 10);
    }

    [Fact]
    public void Calculate_ReturnsNoScoreWhenCoverageIsUnknown()
    {
        var result = CrapCalculator.Calculate(5, coverage: null);

        Assert.Null(result);
    }
}
