namespace Dicom.Infrastructure;

/// <summary>One examination of one (pseudonymized) patient.</summary>
public class Study
{
    public int Id { get; set; }
    public required string StudyInstanceUid { get; set; }
    public required string PatientPseudonym { get; set; }
    public DateOnly? StudyDate { get; set; }
    public List<Series> Series { get; } = [];
}

/// <summary>One image series within a study.</summary>
public class Series
{
    public int Id { get; set; }
    public required string SeriesInstanceUid { get; set; }
    public required string Modality { get; set; }
    public string? BodyPartExamined { get; set; }
    public string? Manufacturer { get; set; }
    public int StudyId { get; set; }
    public required Study Study { get; set; }
    public List<Instance> Instances { get; } = [];
}

/// <summary>One DICOM file (one image) within a series.</summary>
public class Instance
{
    public int Id { get; set; }
    public required string SopInstanceUid { get; set; }
    public int? Rows { get; set; }
    public int? Columns { get; set; }
    public decimal? SliceThickness { get; set; }
    public int SeriesId { get; set; }
    public required Series Series { get; set; }
}
