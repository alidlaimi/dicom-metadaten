namespace Traceability;

/// <summary>The table with the key figures in README.md, between two invisible markers.</summary>
public static class ReadmeMetrics
{
    private const string Start = "<!-- metrics:start (written by scripts/verify.ps1 -Update, checked by the CI) -->";
    private const string End = "<!-- metrics:end -->";

    /// <summary>Counts passed test cases only. The tests of this tool are not tests of the application.</summary>
    public static string Render(int requirementCount, IReadOnlyList<TestCase> tests, IReadOnlyList<TestCase> toolTests)
    {
        var counts = Matrix.Levels.Select(level => tests.Count(test => test.Level == level && IsPassed(test))).ToList();
        return $"| Anforderungen mit Nachweis | {string.Join(" | ", Matrix.Levels)} | Tests der Anwendung | Tests der Nachweis-Prüfung |\n"
            + "|---|---|---|---|---|---|---|---|\n"
            // Only called after a check without errors, so every requirement is proven.
            + $"| **{requirementCount} von {requirementCount} (100 %)** | {string.Join(" | ", counts)} | **{counts.Sum()}** | {toolTests.Count(IsPassed)} |\n";
    }

    /// <summary>Returns the text with the new table, or null if the markers are missing.</summary>
    public static string? Insert(string readme, string table)
    {
        var start = readme.IndexOf(Start, StringComparison.Ordinal);
        var end = readme.IndexOf(End, StringComparison.Ordinal);
        return start < 0 || end < start ? null : $"{readme[..(start + Start.Length)]}\n{table}{readme[end..]}";
    }

    private static bool IsPassed(TestCase test) => test.Outcome == Outcome.Passed;
}
