using System.Text;
using System.Text.RegularExpressions;

namespace Crap4CSharp;

/// <summary>
/// Shared glob-to-regex conversion used for both analysis include/exclude patterns
/// (<see cref="SourceFileSelector"/>) and MSBuild Compile item glob expansion
/// (<see cref="ProjectFileReader"/>). Keeping a single implementation avoids fixing the
/// same wildcard-matching bug in two places.
/// </summary>
internal static class GlobMatcher
{
    public static bool ContainsWildcard(string path) => path.Contains('*') || path.Contains('?');

    public static Regex ToRegex(string pattern) =>
        new(ToRegexPattern(pattern), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static string ToRegexPattern(string pattern)
    {
        var builder = new StringBuilder("^");
        for (var index = 0; index < pattern.Length; index++)
        {
            var character = pattern[index];
            if (character == '*' && index + 1 < pattern.Length && pattern[index + 1] == '*')
            {
                if (index + 2 < pattern.Length && pattern[index + 2] == '/')
                {
                    builder.Append("(?:.*/)?");
                    index += 2;
                }
                else
                {
                    builder.Append(".*");
                    index++;
                }
            }
            else if (character == '*')
            {
                builder.Append("[^/]*");
            }
            else if (character == '?')
            {
                builder.Append("[^/]");
            }
            else
            {
                builder.Append(Regex.Escape(character.ToString()));
            }
        }

        return builder.Append('$').ToString();
    }
}
