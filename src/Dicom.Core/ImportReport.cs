namespace Dicom.Core;

public enum ImportOutcome { Imported, Skipped, Rejected }

/// <summary>Result for one file. Reason and warnings never contain tag values (REQ-014).</summary>
public sealed record ImportFileResult(
    string FileName, ImportOutcome Outcome, string? Reason, IReadOnlyList<string> Warnings);

/// <summary>Lists every processed file, so the three counts always add up to the total (REQ-010).</summary>
public sealed record ImportReport(IReadOnlyList<ImportFileResult> Files)
{
    public int Imported => Count(ImportOutcome.Imported);
    public int Skipped => Count(ImportOutcome.Skipped);
    public int Rejected => Count(ImportOutcome.Rejected);

    private int Count(ImportOutcome outcome) => Files.Count(file => file.Outcome == outcome);
}
