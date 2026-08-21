using System.Xml.Linq;

namespace Crap4CSharp;

public interface ICoverageReader
{
    CoverageData Read(string path);
}

public sealed class CoberturaCoverageReader : ICoverageReader
{
    public CoverageData Read(string path)
    {
        var document = XDocument.Load(path);
        var linesByFile = new Dictionary<string, List<CoverageData.CoveredLine>>(StringComparer.OrdinalIgnoreCase);
        foreach (var classElement in document.Descendants("class"))
        {
            var file = classElement.Attribute("filename")?.Value;
            if (string.IsNullOrWhiteSpace(file))
            {
                continue;
            }

            if (!linesByFile.TryGetValue(file, out var lines))
            {
                lines = [];
                linesByFile[file] = lines;
            }

            foreach (var lineElement in classElement.Descendants("line"))
            {
                if (!int.TryParse(lineElement.Attribute("number")?.Value, out var number))
                {
                    continue;
                }

                var hits = int.TryParse(lineElement.Attribute("hits")?.Value, out var value) ? value : 0;
                lines.Add(new CoverageData.CoveredLine(number, hits > 0));
            }
        }

        return CoverageData.Create(linesByFile);
    }
}
