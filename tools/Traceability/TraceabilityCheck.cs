namespace Traceability;

/// <summary>Reads the files, runs the check and writes or compares docs/rueckverfolgbarkeit.md.</summary>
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

    /// <summary>Returns the exit code: 0 means that everything is fine.</summary>
    public static int Run(string root, bool update, TextWriter output)
    {
        var requirements = RequirementsFile.Parse(File.ReadAllText(Path.Combine(root, "docs", "anforderungen.md")));
        var tests = new List<TestCase>();
        var errors = new List<string>();
        foreach (var (level, file, parse) in Sources)
        {
            var path = Path.Combine(root, "artifacts", "test-results", file);
            if (File.Exists(path))
            {
                tests.AddRange(parse(level, File.ReadAllText(path)));
            }
            else
            {
                errors.Add($"Testebene «{level}»: Das Resultat {file} fehlt. Sind die Tests gelaufen?");
            }
        }

        errors.AddRange(Matrix.Check(requirements, tests));
        if (errors.Count > 0)
        {
            output.WriteLine($"Rückverfolgbarkeit: {errors.Count} Problem(e)");
            errors.ForEach(error => output.WriteLine("- " + error));
            return 1;
        }

        var matrixPath = Path.Combine(root, "docs", "rueckverfolgbarkeit.md");
        var matrix = Matrix.Render(requirements, tests);
        if (update)
        {
            File.WriteAllText(matrixPath, matrix);
        }
        else if (!File.Exists(matrixPath) || File.ReadAllText(matrixPath).ReplaceLineEndings("\n") != matrix)
        {
            output.WriteLine("docs/rueckverfolgbarkeit.md ist veraltet. Bitte scripts/verify.ps1 -Update ausführen.");
            return 1;
        }

        output.WriteLine($"Rückverfolgbarkeit: {requirements.Count} von {requirements.Count} Anforderungen nachgewiesen.");
        foreach (var level in Matrix.Levels)
        {
            output.WriteLine($"- {level}: {tests.Count(test => test.Level == level && test.Outcome == Outcome.Passed)} bestandene Testfälle");
        }

        return 0;
    }
}
