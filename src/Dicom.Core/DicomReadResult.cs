using System.Diagnostics.CodeAnalysis;

namespace Dicom.Core;

/// <summary>
/// Either metadata or the reason for the rejection.
/// Reasons and warnings name tags, but never contain tag values (REQ-014).
/// </summary>
public sealed class DicomReadResult
{
    private DicomReadResult(InstanceMetadata? metadata, string? rejectionReason, IReadOnlyList<string> warnings)
    {
        Metadata = metadata;
        RejectionReason = rejectionReason;
        Warnings = warnings;
    }

    // Tells the compiler which property is not null in which case.
    [MemberNotNullWhen(true, nameof(Metadata))]
    [MemberNotNullWhen(false, nameof(RejectionReason))]
    public bool IsSuccess => Metadata is not null;

    public InstanceMetadata? Metadata { get; }

    public string? RejectionReason { get; }

    /// <summary>One entry per optional tag that was left empty because its value is invalid.</summary>
    public IReadOnlyList<string> Warnings { get; }

    public static DicomReadResult Success(InstanceMetadata metadata, IReadOnlyList<string> warnings) =>
        new(metadata, null, warnings);

    public static DicomReadResult Rejected(string reason) => new(null, reason, []);
}
