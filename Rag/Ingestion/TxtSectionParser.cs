using System.Text.RegularExpressions;
using ErpRagBlazorApp.Rag.Models;

namespace ErpRagBlazorApp.Rag.Ingestion;

public static class TxtSectionParser
{
    private static readonly Regex HeaderRegex =
        new(@"^(?<title>.+?)\s*\((?<path>[^)]*?>[^)]*?)\)\s*$",
            RegexOptions.Compiled);

    public static List<RagSection> Parse(string txt, string sourceFile)
    {
        var lines = txt.Split('\n')
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();

        var sections = new List<RagSection>();
        RagSection? current = null;

        foreach (var line in lines)
        {
            if (line.StartsWith("Flow:", StringComparison.OrdinalIgnoreCase))
                continue;

            var m = HeaderRegex.Match(line);
            if (m.Success)
            {
                if (current != null)
                    sections.Add(current);

                current = new RagSection
                {
                    Title = m.Groups["title"].Value.Trim(),
                    Path = m.Groups["path"].Value.Trim(),
                    SourceFile = sourceFile
                };
                continue;
            }

            if (current == null)
                continue;

            if (line.StartsWith("Purpose:", StringComparison.OrdinalIgnoreCase))
            {
                current.Purpose = line.Substring("Purpose:".Length).Trim();
                continue;
            }

            if (Regex.IsMatch(line, @"^\d+[\.\)]\s*"))
            {
                var step = Regex.Replace(line, @"^\d+[\.\)]\s*", "").Trim();
                if (!string.IsNullOrWhiteSpace(step))
                    current.Steps.Add(step);
            }
        }

        if (current != null)
            sections.Add(current);

        return sections;
    }
}
