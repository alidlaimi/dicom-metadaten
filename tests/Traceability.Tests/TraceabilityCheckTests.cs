namespace Traceability.Tests;

/// <summary>Runs the whole check with small result files in the formats of xUnit, Vitest and Playwright.</summary>
public sealed class TraceabilityCheckTests : IDisposable
{
    private const string MetricsStart = "<!-- metrics:start (written by scripts/verify.ps1 -Update, checked by the CI) -->";
    private const string MetricsEnd = "<!-- metrics:end -->";

    private readonly string _root = Directory.CreateTempSubdirectory("traceability-").FullName;
    private readonly StringWriter _output = new();

    public TraceabilityCheckTests()
    {
        Write("docs/anforderungen.md", """
            | ID | Anforderung | Testebene |
            |---|---|---|
            | REQ-001 | Erste. | Unit, Integration, API |
            | REQ-002 | Zweite. | Frontend, E2E |

            **REQ-001 – Text.** Not a table row.
            """);
        foreach (var project in new[] { "Core", "Infrastructure", "Api" })
        {
            Write($"artifacts/test-results/Dicom.{project}.Tests.xml", Xunit("Pass"));
        }

        Write("artifacts/test-results/frontend.json", Vitest("passed"));
        Write("artifacts/test-results/e2e.json", Playwright("expected", "passed"));
        Write("artifacts/test-results/Traceability.Tests.xml", Xunit("Pass"));
        Write("README.md", $"# Title\n\n{MetricsStart}\n{MetricsEnd}\n\nMore text.\n");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Update_WritesTheMatrixAndTheCheckAcceptsIt()
    {
        Assert.Equal(0, Run(update: true));
        var matrix = File.ReadAllText(MatrixPath);
        Assert.Contains("- Unit: `SomeTests.Works` (2 Fälle)", matrix);
        Assert.Contains("- Frontend: `Page.test.tsx: shows it`", matrix);
        Assert.Contains("- E2E: `app.spec.ts: import`", matrix);

        // Git may check out the file with Windows line endings.
        File.WriteAllText(MatrixPath, matrix.Replace("\n", "\r\n"));
        Assert.Equal(0, Run());
    }

    [Fact]
    public void MissingOrOutdatedMatrix_Fails()
    {
        Assert.Equal(1, Run());

        Run(update: true);
        File.AppendAllText(MatrixPath, "changed by hand");

        Assert.Equal(1, Run());
        Assert.Contains("ist veraltet", _output.ToString());
    }

    [Fact]
    public void Update_WritesTheKeyFiguresAndKeepsTheRestOfTheReadme()
    {
        Run(update: true);

        // Three times 3 cases from xUnit, one each from Vitest and Playwright. The tool tests are not in the sum.
        Assert.Equal(
            $"""
            # Title

            {MetricsStart}
            | Anforderungen mit Nachweis | Unit | Integration | API | Frontend | E2E | Tests der Anwendung | Tests der Nachweis-Prüfung |
            |---|---|---|---|---|---|---|---|
            | **2 von 2 (100 %)** | 3 | 3 | 3 | 1 | 1 | **11** | 3 |
            {MetricsEnd}

            More text.

            """.ReplaceLineEndings("\n"),
            File.ReadAllText(ReadmePath));
    }

    [Fact]
    public void WrongKeyFigureInTheReadme_Fails()
    {
        Run(update: true);
        File.WriteAllText(ReadmePath, File.ReadAllText(ReadmePath).Replace("**11**", "**12**"));

        Assert.Equal(1, Run());
        Assert.Contains("README.md: Die Kennzahlen stimmen nicht", _output.ToString());
        Assert.DoesNotContain("rueckverfolgbarkeit.md ist veraltet", _output.ToString());
    }

    [Fact]
    public void ReadmeWithoutMarkers_Fails()
    {
        Write("README.md", "# Title");

        AssertFails("README.md: Die Markierungen für die Kennzahlen fehlen.");
    }

    [Theory]
    [InlineData("Traceability.Tests.xml", "Nachweis-Prüfung")]
    [InlineData("Dicom.Core.Tests.xml", "Unit")]
    [InlineData("frontend.json", "Frontend")]
    [InlineData("e2e.json", "E2E")]
    public void MissingResultFile_Fails(string file, string level)
    {
        File.Delete(Path.Combine(_root, "artifacts/test-results", file));

        Assert.Equal(1, Run());
        Assert.Contains($"Testebene «{level}»: Das Resultat {file} fehlt.", _output.ToString());
    }

    [Theory]
    [InlineData("Skip")]
    [InlineData("Fail")]
    public void XunitTestWithoutSuccess_IsNoProof(string result)
    {
        Write("artifacts/test-results/Dicom.Core.Tests.xml", Xunit(result));

        AssertFails("REQ-001: Auf der Testebene «Unit» gibt es keinen bestandenen Test.");
    }

    [Theory]
    [InlineData("skipped")]
    [InlineData("todo")]
    [InlineData("failed")]
    public void VitestTestWithoutSuccess_IsNoProof(string status)
    {
        Write("artifacts/test-results/frontend.json", Vitest(status));

        AssertFails("REQ-002: Auf der Testebene «Frontend» gibt es keinen bestandenen Test.");
    }

    [Theory]
    [InlineData("skipped", "skipped")]
    [InlineData("unexpected", "failed")]
    [InlineData("flaky", "passed")]
    [InlineData("expected", "failed")] // test.fail(): the failure is expected.
    public void PlaywrightTestWithoutSuccess_IsNoProof(string status, string result)
    {
        Write("artifacts/test-results/e2e.json", Playwright(status, result));

        AssertFails("REQ-002: Auf der Testebene «E2E» gibt es keinen bestandenen Test.");
    }

    [Fact]
    public void MisspeltRequirementInATitle_IsFound()
    {
        Write("artifacts/test-results/frontend.json", Vitest("passed").Replace("[REQ-002]", "[REQ-002] [REQ-2]"));

        AssertFails("REQ-2: Unbekannte Anforderung in Test: Frontend, Page.test.tsx: shows it");
    }

    private string MatrixPath => Path.Combine(_root, "docs", "rueckverfolgbarkeit.md");

    private string ReadmePath => Path.Combine(_root, "README.md");

    private int Run(bool update = false) => TraceabilityCheck.Run(_root, update, _output);

    private void AssertFails(string message)
    {
        // Even with "update", no matrix is written as long as a proof is missing.
        Assert.Equal(1, Run(update: true));
        Assert.Contains(message, _output.ToString());
        Assert.False(File.Exists(MatrixPath));
    }

    private void Write(string path, string content)
    {
        var target = Path.Combine(_root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, content);
    }

    private static string Xunit(string result) => $"""
        <assemblies><assembly><collection>
          <test type="Some.Namespace.SomeTests" method="Works(value: 1)" result="{result}">
            <traits><trait name="Requirement" value="REQ-001" /><trait name="Other" value="x" /></traits>
          </test>
          <test type="Some.Namespace.SomeTests" method="Works(value: 2)" result="{result}">
            <traits><trait name="Requirement" value="REQ-001" /></traits>
          </test>
          <test type="Some.Namespace.SomeTests" method="WithoutRequirement" result="Pass" />
        </collection></assembly></assemblies>
        """;

    private static string Vitest(string status) => $$"""
        { "testResults": [ { "name": "C:/web/src/Page.test.tsx", "assertionResults": [
          { "title": "[REQ-002] shows it", "status": "{{status}}" } ] } ] }
        """;

    private static string Playwright(string status, string result) => $$"""
        { "suites": [ { "suites": [ { "specs": [ { "title": "[REQ-002] import", "file": "app.spec.ts",
          "tests": [ { "status": "{{status}}", "results": [ { "status": "{{result}}" } ] } ] } ] } ] } ] }
        """;
}
