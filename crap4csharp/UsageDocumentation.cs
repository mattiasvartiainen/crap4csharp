namespace Crap4CSharp;

internal static class UsageDocumentation
{
    private const string ResourceName = "Crap4CSharp.UsageGuide.md";
    private const string ExamplesHeading = "## Examples";

    public static void WriteExamples(TextWriter output)
    {
        var guide = ReadGuide();
        var sectionStart = guide.IndexOf(ExamplesHeading, StringComparison.Ordinal);
        if (sectionStart < 0)
        {
            throw new InvalidOperationException("The bundled usage guide does not contain an Examples section.");
        }

        var sectionEnd = guide.IndexOf("\n## ", sectionStart + ExamplesHeading.Length, StringComparison.Ordinal);
        var examples = sectionEnd < 0 ? guide[sectionStart..] : guide[sectionStart..sectionEnd];
        output.WriteLine(Render(examples));
    }

    public static void WriteGuide(TextWriter output) => output.WriteLine(Render(ReadGuide()));

    private static string Render(string markdown)
    {
        var fence = new string((char)96, 3);
        var backtick = ((char)96).ToString();
        var lines = markdown.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n')
            .Where(line => !line.TrimStart().StartsWith(fence, StringComparison.Ordinal))
            .Select(line => line.TrimStart().StartsWith('#')
                ? line.TrimStart().TrimStart('#', ' ')
                : line.Replace(backtick, string.Empty, StringComparison.Ordinal));
        return string.Join(Environment.NewLine, lines).Trim();
    }

    private static string ReadGuide()
    {
        using var stream = typeof(UsageDocumentation).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The bundled usage guide resource '{ResourceName}' was not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
