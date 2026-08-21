using Crap4CSharp;

namespace Crap4CSharp.Tests;

public class ChangedSourceSelectorTests
{
    [Fact]
    public void Select_IntersectsChangedFilesWithDiscoveredSources()
    {
        using var fixture = DirectoryFixture.Create();
        var includedSource = Path.Combine(fixture.Path, "Included.cs");
        var outsideSource = Path.Combine(fixture.Path, "Outside.cs");
        var unrelatedChange = Path.Combine(fixture.Path, "Unrelated.cs");

        var selected = new ChangedSourceSelector().Select(
            [includedSource, outsideSource],
            [includedSource, unrelatedChange]);

        Assert.Equal([includedSource], selected);
    }

    [Fact]
    public void Select_ThrowsWhenNoChangedSourceMatches()
    {
        using var fixture = DirectoryFixture.Create();

        var exception = Assert.Throws<FileNotFoundException>(() =>
            new ChangedSourceSelector().Select(
                [Path.Combine(fixture.Path, "Source.cs")],
                [Path.Combine(fixture.Path, "Other.cs")]));

        Assert.Contains("No changed C# source files matched", exception.Message);
    }
}
