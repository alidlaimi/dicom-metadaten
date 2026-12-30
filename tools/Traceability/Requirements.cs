using System.Text.RegularExpressions;

namespace Traceability;

/// <summary>One row of the overview table in docs/anforderungen.md.</summary>
public sealed record Requirement(string Id, string Text, IReadOnlyList<string> Levels);

public static partial class RequirementsFile
{
    // Example: | REQ-001 | Eine gültige DICOM-Datei wird eingelesen. | Unit, Integration |
    [GeneratedRegex(@"^\|\s*(REQ-[^|\s]+)\s*\|([^|]+)\|([^|]+)\|\s*$", RegexOptions.Multiline)]
    private static partial Regex TableRow();

    public static List<Requirement> Parse(string markdown) =>
        TableRow().Matches(markdown.ReplaceLineEndings("\n"))
            .Select(row => new Requirement(
                row.Groups[1].Value,
                row.Groups[2].Value.Trim(),
                row.Groups[3].Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)))
            .ToList();
}
