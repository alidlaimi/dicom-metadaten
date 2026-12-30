using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Traceability;

public enum Outcome { Passed, Failed, Skipped }

/// <summary>One executed test case and the requirements it refers to.</summary>
public sealed record TestCase(string Level, string Name, Outcome Outcome, IReadOnlyList<string> Requirements);

/// <summary>Reads the result files of the three test tools.</summary>
public static partial class TestResults
{
    // [REQ-001] in the title of a Vitest or Playwright test. Also finds misspelt IDs such as [REQ-1].
    [GeneratedRegex(@"\[(REQ[^\]]*)\]\s*")]
    private static partial Regex RequirementInTitle();

    public static List<TestCase> ParseXunit(string level, string xml) =>
        XDocument.Parse(xml).Descendants("test")
            .Select(test => new TestCase(
                level,
                // Without namespace and parameters, so that the cases of one test method can be grouped.
                $"{((string)test.Attribute("type")!).Split('.')[^1]}.{((string)test.Attribute("method")!).Split('(')[0]}",
                (string?)test.Attribute("result") switch
                {
                    "Pass" => Outcome.Passed,
                    "Fail" => Outcome.Failed,
                    _ => Outcome.Skipped,
                },
                test.Descendants("trait")
                    .Where(trait => (string?)trait.Attribute("name") == "Requirement")
                    .Select(trait => (string)trait.Attribute("value")!)
                    .ToList()))
            .ToList();

    public static List<TestCase> ParseVitest(string level, string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetProperty("testResults").EnumerateArray()
            .SelectMany(file => file.GetProperty("assertionResults").EnumerateArray().Select(test =>
                FromTitle(level, Text(file, "name"), Text(test, "title"), Text(test, "status") switch
                {
                    "passed" => Outcome.Passed,
                    "failed" => Outcome.Failed,
                    _ => Outcome.Skipped,
                })))
            .ToList();
    }

    public static List<TestCase> ParsePlaywright(string level, string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetProperty("suites").EnumerateArray()
            .SelectMany(suite => ReadSuite(level, suite)).ToList();
    }

    // Suites can contain further suites.
    private static IEnumerable<TestCase> ReadSuite(string level, JsonElement suite)
    {
        foreach (var spec in Items(suite, "specs"))
        {
            foreach (var test in Items(spec, "tests"))
            {
                // "expected" alone is not enough: test.fail() also expects a failure.
                var outcome = Text(test, "status") switch
                {
                    "skipped" => Outcome.Skipped,
                    "expected" when Text(Items(test, "results").Last(), "status") == "passed" => Outcome.Passed,
                    _ => Outcome.Failed,
                };
                yield return FromTitle(level, Text(spec, "file"), Text(spec, "title"), outcome);
            }
        }

        foreach (var test in Items(suite, "suites").SelectMany(child => ReadSuite(level, child)))
        {
            yield return test;
        }
    }

    private static TestCase FromTitle(string level, string file, string title, Outcome outcome) =>
        new(level,
            $"{file.Split('/', '\\')[^1]}: {RequirementInTitle().Replace(title, "")}",
            outcome,
            RequirementInTitle().Matches(title).Select(match => match.Groups[1].Value).ToList());

    private static string Text(JsonElement element, string property) => element.GetProperty(property).GetString()!;

    private static IEnumerable<JsonElement> Items(JsonElement element, string property) =>
        element.TryGetProperty(property, out var items) ? items.EnumerateArray() : [];
}
