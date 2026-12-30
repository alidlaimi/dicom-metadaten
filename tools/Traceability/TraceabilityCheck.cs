namespace Traceability;

/// <summary>Reads the files, runs the check and writes or compares the matrix and the key figures in README.md.</summary>
public static class TraceabilityCheck
{
    private static readonly (string Level, string File, Func<string, string, List<TestCase>> Parse)[] Sources =
    [
        ("Unit", "Dicom.Core.Tests.xml", TestResults.ParseXunit),
        ("Integration", "Dicom.Infrastructure.Tests.xml", TestResults.ParseXunit),
        ("API", "Dicom.Api.Tests.xml", TestResults.ParseXunit),
        ("Frontend", "frontend.json", TestResults.ParseVitest),
        ("E2E", "e2e.json", TestResults.ParsePlaywright),
    ];

    /// <summary>The tests of this tool. They are counted separately and prove no requirement.</summary>
    private const string ToolResults = "Traceability.Tests.xml";

    /// <summary>Returns the exit code: 0 means that everything is fine.</summary>
    public static int Run(string root, bool update, TextWriter output)
    {
        var requirements = RequirementsFile.Parse(File.ReadAllText(Path.Combine(root, "docs", "anforderungen.md")));
        var tests = new List<TestCase>();
        var errors = new List<string>();
        foreach (var (level, file, parse) in Sources)
        {
            tests.AddRange(Read(level, file, parse));
        }

        var toolTests = Read("Nachweis-Prüfung", ToolResults, TestResults.ParseXunit);
        errors.AddRange(Matrix.Check(requirements, tests));
        if (errors.Count > 0)
        {
            output.WriteLine($"Rückverfolgbarkeit: {errors.Count} Problem(e)");
            errors.ForEach(error => output.WriteLine("- " + error));
            return 1;
        }

        var readmePath = Path.Combine(root, "README.md");
        var readme = ReadOrEmpty(readmePath);
        var newReadme = ReadmeMetrics.Insert(readme, ReadmeMetrics.Render(requirements.Count, tests, toolTests));
        if (newReadme is null)
        {
            output.WriteLine("README.md: Die Markierungen für die Kennzahlen fehlen.");
            return 1;
        }

        var matrixPath = Path.Combine(root, "docs", "rueckverfolgbarkeit.md");
        var matrix = Matrix.Render(requirements, tests);
        if (update)
        {
            File.WriteAllText(matrixPath, matrix);
            File.WriteAllText(readmePath, newReadme);
        }
        else
        {
            var outdated = new List<string>();
            if (ReadOrEmpty(matrixPath) != matrix)
            {
                outdated.Add("docs/rueckverfolgbarkeit.md ist veraltet.");
            }

            if (readme != newReadme)
            {
                outdated.Add("README.md: Die Kennzahlen stimmen nicht mit den Testresultaten überein.");
            }

            if (outdated.Count > 0)
            {
                outdated.ForEach(output.WriteLine);
                output.WriteLine("Bitte scripts/verify.ps1 -Update ausführen.");
                return 1;
            }
        }

        output.WriteLine($"Rückverfolgbarkeit: {requirements.Count} von {requirements.Count} Anforderungen nachgewiesen.");
        foreach (var level in Matrix.Levels)
        {
            output.WriteLine($"- {level}: {tests.Count(test => test.Level == level && test.Outcome == Outcome.Passed)} bestandene Testfälle");
        }

        output.WriteLine($"- Zusätzlich Tests der Nachweis-Prüfung: {toolTests.Count(test => test.Outcome == Outcome.Passed)}");
        return 0;

        List<TestCase> Read(string level, string file, Func<string, string, List<TestCase>> parse)
        {
            var path = Path.Combine(root, "artifacts", "test-results", file);
            if (File.Exists(path))
            {
                return parse(level, File.ReadAllText(path));
            }

            errors.Add($"Testebene «{level}»: Das Resultat {file} fehlt. Sind die Tests gelaufen?");
            return [];
        }
    }

    // Git may check out files with Windows line endings.
    private static string ReadOrEmpty(string path) =>
        File.Exists(path) ? File.ReadAllText(path).ReplaceLineEndings("\n") : "";
}
