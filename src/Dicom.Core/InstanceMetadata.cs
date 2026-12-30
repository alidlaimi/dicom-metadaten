namespace Dicom.Core;

/// <summary>
/// All values that may leave the reader. This record is the allow list (REQ-006):
/// a tag without a property here cannot be stored.
/// </summary>
public sealed record InstanceMetadata
{
    /// <summary>Replaces the PatientID. The original value is not kept.</summary>
    public required string PatientPseudonym { get; init; }

    public required string StudyInstanceUid { get; init; }
    public required string SeriesInstanceUid { get; init; }
    public required string SopInstanceUid { get; init; }
    public required string Modality { get; init; }

    public string? BodyPartExamined { get; init; }
    public DateOnly? StudyDate { get; init; }
    public string? Manufacturer { get; init; }
    public int? Rows { get; init; }
    public int? Columns { get; init; }

    /// <summary>Slice thickness in millimetres.</summary>
    public decimal? SliceThickness { get; init; }
}
