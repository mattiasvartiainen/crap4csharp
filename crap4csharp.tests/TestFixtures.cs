namespace Crap4CSharp.Tests;

internal sealed class SourceFixture : IDisposable
{
    private readonly string directory;

    private SourceFixture(string directory, string filePath)
    {
        this.directory = directory;
        FilePath = filePath;
    }

    public string FilePath { get; }

    public static SourceFixture Create(string relativePath, string source)
    {
        var directory = Path.Combine(Path.GetTempPath(), "crap4csharp-tests", Guid.NewGuid().ToString("N"));
        var filePath = Path.Combine(directory, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        File.WriteAllText(filePath, source);
        return new SourceFixture(directory, filePath);
    }

    public void Dispose()
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}

internal sealed class CoberturaFixture : IDisposable
{
    private readonly string directory;

    private CoberturaFixture(string directory, string filePath)
    {
        this.directory = directory;
        FilePath = filePath;
    }

    public string FilePath { get; }

    public static CoberturaFixture Create(string sourceFile, string lines)
    {
        var directory = Path.Combine(Path.GetTempPath(), "crap4csharp-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var filePath = Path.Combine(directory, "coverage.cobertura.xml");
        var relativeSource = Path.GetRelativePath(Directory.GetCurrentDirectory(), sourceFile).Replace('\\', '/');
        var xml = $"""
            <?xml version="1.0" encoding="utf-8"?>
            <coverage>
              <packages>
                <package name="fixture">
                  <classes>
                    <class filename="{relativeSource}" name="Fixture">
                      <lines>
                        {lines}
                      </lines>
                    </class>
                  </classes>
                </package>
              </packages>
            </coverage>
            """;
        File.WriteAllText(filePath, xml);
        return new CoberturaFixture(directory, filePath);
    }

    public void Dispose()
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
