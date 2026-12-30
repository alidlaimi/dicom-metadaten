using System.Text;

namespace Traceability;

/// <summary>Compares requirements with test results and writes the matrix.</summary>
public static class Matrix
{
    public static readonly string[] Levels = ["Unit", "Integration", "API", "Frontend", "E2E"];

    /// <summary>Returns one message per problem. An empty list means that every requirement is proven.</summary>
    public static List<string> Check(IReadOnlyList<Requirement> requirements, IReadOnlyList<TestCase> tests)
    {
        var errors = new List<string>();
        if (requirements.Count == 0)
        {
            errors.Add("Keine Anforderungen in docs/anforderungen.md gefunden.");
        }

        foreach (var group in requirements.GroupBy(requirement => requirement.Id).Where(group => group.Count() > 1))
        {
            errors.Add($"{group.Key}: Die ID kommt mehrfach vor.");
        }

        foreach (var requirement in requirements)
        {
            foreach (var level in requirement.Levels.Except(Levels))
            {
                errors.Add($"{requirement.Id}: Die Testebene «{level}» ist unbekannt.");
            }

            if (requirement.Levels.Count == 0)
            {
                errors.Add($"{requirement.Id}: Es ist keine Testebene genannt.");
            }

            var linked = tests.Where(test => test.Requirements.Contains(requirement.Id)).ToList();
            // Skipped and failed tests are no proof.
            var proven = linked.Where(test => test.Outcome == Outcome.Passed).Select(test => test.Level).ToHashSet();
            if (proven.Count == 0)
            {
                errors.Add($"{requirement.Id}: Kein bestandener Test vorhanden.");
            }
            else
            {
                errors.AddRange(requirement.Levels.Intersect(Levels).Where(level => !proven.Contains(level))
                    .Select(level => $"{requirement.Id}: Auf der Testebene «{level}» gibt es keinen bestandenen Test."));
            }

            // Other passed tests must not hide a failed one.
            errors.AddRange(linked.Where(test => test.Outcome == Outcome.Failed)
                .Select(test => $"{requirement.Id}: Test fehlgeschlagen: {test.Level}, {test.Name}"));
        }

        var known = requirements.Select(requirement => requirement.Id).ToHashSet();
        errors.AddRange(tests
            .SelectMany(test => test.Requirements.Where(id => !known.Contains(id))
                .Select(id => $"{id}: Unbekannte Anforderung in Test: {test.Level}, {test.Name}"))
            .Distinct());
        return errors;
    }

    /// <summary>Contains no date, duration or order of execution, so the same tests always give the same text.</summary>
    public static string Render(IReadOnlyList<Requirement> requirements, IReadOnlyList<TestCase> tests)
    {
        var passed = tests.Where(test => test.Outcome == Outcome.Passed).ToList();
        var text = new StringBuilder();
        text.Append("""
            # Rückverfolgbarkeit

            Diese Datei wird aus [anforderungen.md](anforderungen.md) und den Resultaten echter Testläufe erzeugt. **Nicht von Hand ändern**, sondern `scripts/verify.ps1 -Update` ausführen. Die CI schlägt fehl, wenn ein Nachweis fehlt oder die Datei veraltet ist.

            Gezählt werden nur bestandene Testfälle. Ein Testfall kann mehrere Anforderungen belegen. **Fett** ist eine Ebene, die für die Anforderung verlangt ist.


            """.ReplaceLineEndings("\n"));

        text.Append("| ID | Anforderung |").AppendJoin("", Levels.Select(level => $" {level} |")).Append(" Ergebnis |\n");
        text.Append("|---|---|").AppendJoin("", Levels.Select(_ => "---|")).Append("---|\n");
        foreach (var requirement in requirements)
        {
            text.Append($"| [{requirement.Id}](#{requirement.Id.ToLowerInvariant()}) | {requirement.Text} |");
            foreach (var level in Levels)
            {
                var count = passed.Count(test => test.Level == level && test.Requirements.Contains(requirement.Id));
                var cell = count == 0 ? "–" : count.ToString();
                text.Append(requirement.Levels.Contains(level) ? $" **{cell}** |" : $" {cell} |");
            }

            text.Append(" nachgewiesen |\n");
        }

        text.Append("\n## Nachweise\n");
        foreach (var requirement in requirements)
        {
            text.Append($"\n### {requirement.Id}\n\n{requirement.Text}\n\n");
            var groups = passed.Where(test => test.Requirements.Contains(requirement.Id))
                .GroupBy(test => (test.Level, test.Name))
                .OrderBy(group => Array.IndexOf(Levels, group.Key.Level))
                .ThenBy(group => group.Key.Name, StringComparer.Ordinal);
            foreach (var group in groups)
            {
                var cases = group.Count() == 1 ? "" : $" ({group.Count()} Fälle)";
                text.Append($"- {group.Key.Level}: `{group.Key.Name.Replace('`', '\'')}`{cases}\n");
            }
        }

        return text.ToString();
    }
}
