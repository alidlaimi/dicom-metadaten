namespace Traceability.Tests;

public class MatrixTests
{
    private static readonly Requirement Requirement = new("REQ-001", "Text.", ["Unit", "API"]);

    [Fact]
    public void PassedTestsOnAllLevels_GiveNoError()
    {
        Assert.Empty(Check(Test("Unit"), Test("API")));
    }

    [Theory]
    [InlineData(Outcome.Failed)]
    [InlineData(Outcome.Skipped)]
    public void FailedOrSkippedTests_AreNoProof(Outcome outcome)
    {
        Assert.Contains("REQ-001: Kein bestandener Test vorhanden.", Check(Test("Unit", outcome), Test("API", outcome)));
    }

    [Fact]
    public void RequirementWithoutTest_IsAnError()
    {
        Assert.Equal(["REQ-001: Kein bestandener Test vorhanden."], Check());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(Outcome.Skipped)]
    public void MissingLevel_IsAnError(Outcome? apiOutcome)
    {
        TestCase[] tests = apiOutcome is null ? [Test("Unit")] : [Test("Unit"), Test("API", apiOutcome.Value)];

        Assert.Equal(["REQ-001: Auf der Testebene «API» gibt es keinen bestandenen Test."], Check(tests));
    }

    [Fact]
    public void FailedTest_IsNotHiddenByPassedTests()
    {
        Assert.Equal(
            ["REQ-001: Test fehlgeschlagen: Unit, A.B"],
            Check(Test("Unit"), Test("API"), Test("Unit", Outcome.Failed)));
    }

    [Fact]
    public void UnknownRequirement_IsAnError()
    {
        Assert.Equal(
            ["REQ-999: Unbekannte Anforderung in Test: Unit, A.B"],
            Check(Test("Unit"), Test("API"), Test("Unit", Outcome.Passed, "REQ-999")));
    }

    [Fact]
    public void FaultyRequirementTable_IsAnError()
    {
        Assert.Equal(["Keine Anforderungen in docs/anforderungen.md gefunden."], Matrix.Check([], []));
        Assert.Contains("REQ-001: Die ID kommt mehrfach vor.", Matrix.Check([Requirement, Requirement], []));
        Assert.Contains(
            "REQ-001: Die Testebene «Untit» ist unbekannt.",
            Matrix.Check([Requirement with { Levels = ["Untit"] }], [Test("Unit")]));
    }

    [Fact]
    public void Matrix_DoesNotDependOnTheOrderOfExecution()
    {
        TestCase[] tests = [Test("Unit"), Test("API"), Test("Unit") with { Name = "A.C" }, Test("Unit")];

        var matrix = Matrix.Render([Requirement], tests);

        Assert.Equal(matrix, Matrix.Render([Requirement], tests.Reverse().ToList()));
        Assert.Contains("| **3** | – | **1** | – | – | nachgewiesen |", matrix);
        Assert.Contains("- Unit: `A.B` (2 Fälle)\n- Unit: `A.C`\n- API: `A.B`\n", matrix);
    }

    private static List<string> Check(params TestCase[] tests) => Matrix.Check([Requirement], tests);

    private static TestCase Test(string level, Outcome outcome = Outcome.Passed, string requirement = "REQ-001") =>
        new(level, "A.B", outcome, [requirement]);
}
