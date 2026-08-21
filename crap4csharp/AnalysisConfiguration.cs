using System.Text.Json;

namespace Crap4CSharp;

public sealed class AnalysisConfiguration
{
    public const string DefaultFileName = ".crap4csharp.json";

    private AnalysisConfiguration(IReadOnlyList<string> includePatterns, IReadOnlyList<string> excludePatterns, string? filePath)
    {
        IncludePatterns = includePatterns;
        ExcludePatterns = excludePatterns;
        FilePath = filePath;
    }

    public IReadOnlyList<string> IncludePatterns { get; }

    public IReadOnlyList<string> ExcludePatterns { get; }

    public string? FilePath { get; }

    public static AnalysisConfiguration Load(string root, string? explicitPath, string currentDirectory)
    {
        var configPath = explicitPath is null
            ? Path.Combine(root, DefaultFileName)
            : Path.GetFullPath(explicitPath, currentDirectory);

        if (!File.Exists(configPath))
        {
            if (explicitPath is not null)
            {
                throw new FileNotFoundException($"Configuration file was not found: {explicitPath}", configPath);
            }

            return new AnalysisConfiguration([], [], null);
        }

        try
        {
            using var stream = File.OpenRead(configPath);
            var document = JsonSerializer.Deserialize<ConfigurationDocument>(stream, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? new ConfigurationDocument();
            var includePatterns = document.Include is { Count: > 0 }
                ? document.Include
                : document.SourceRoots ?? [];
            return new AnalysisConfiguration(
                NormalizePatterns(includePatterns),
                NormalizePatterns(document.Exclude ?? []),
                Path.GetFullPath(configPath));
        }
        catch (JsonException exception)
        {
            throw new ArgumentException($"Configuration file is not valid JSON: {configPath}", exception);
        }
    }

    private static IReadOnlyList<string> NormalizePatterns(IEnumerable<string> patterns)
    {
        return patterns
            .Where(pattern => !string.IsNullOrWhiteSpace(pattern))
            .Select(pattern => pattern.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private sealed class ConfigurationDocument
    {
        public List<string>? Include { get; set; }
        public List<string>? SourceRoots { get; set; }
        public List<string>? Exclude { get; set; }
    }
}
