using System.Globalization;
using FellowOakDicom;

namespace Dicom.Core;

/// <summary>Reads the allowed tags of one DICOM file and pseudonymizes the patient while reading.</summary>
public sealed class DicomMetadataReader(Pseudonymizer pseudonymizer)
{
    public async Task<DicomReadResult> ReadAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        DicomDataset dataset;
        try
        {
            // Large tags such as pixel data are not needed.
            var file = await DicomFile.OpenAsync(stream, FileReadOption.SkipLargeTags);
            dataset = file.Dataset;
        }
        // Broken input can make the parser fail in many ways, and one file must not stop an import (REQ-009).
        // The exception message is dropped, because it may contain tag values.
        catch (Exception)
        {
            return DicomReadResult.Rejected("Not a readable DICOM file");
        }

        return ReadDataset(dataset);
    }

    private DicomReadResult ReadDataset(DicomDataset dataset)
    {
        var required = new Dictionary<DicomTag, string>();
        foreach (var (tag, isValid) in RequiredTags)
        {
            var (state, value) = ReadSingleValue(dataset, tag);
            if (state == ValueState.Missing)
            {
                return DicomReadResult.Rejected($"Required tag missing: {NameOf(tag)}");
            }

            if (state == ValueState.Invalid || !isValid(value))
            {
                return DicomReadResult.Rejected($"Required tag invalid: {NameOf(tag)}");
            }

            required[tag] = value;
        }

        var warnings = new List<string>();
        var metadata = new InstanceMetadata
        {
            PatientPseudonym = pseudonymizer.CreatePseudonym(required[DicomTag.PatientID]),
            StudyInstanceUid = required[DicomTag.StudyInstanceUID],
            SeriesInstanceUid = required[DicomTag.SeriesInstanceUID],
            SopInstanceUid = required[DicomTag.SOPInstanceUID],
            Modality = required[DicomTag.Modality],
            BodyPartExamined = ReadOptionalText(dataset, DicomTag.BodyPartExamined, DicomVR.CS, warnings),
            StudyDate = ReadOptional(dataset, DicomTag.StudyDate, ParseDate, warnings),
            Manufacturer = ReadOptionalText(dataset, DicomTag.Manufacturer, DicomVR.LO, warnings),
            Rows = ReadOptional(dataset, DicomTag.Rows, ParsePositiveInt, warnings),
            Columns = ReadOptional(dataset, DicomTag.Columns, ParsePositiveInt, warnings),
            SliceThickness = ReadOptional(dataset, DicomTag.SliceThickness, ParsePositiveDecimal, warnings),
        };

        return DicomReadResult.Success(metadata, warnings);
    }

    private static readonly (DicomTag Tag, Func<string, bool> IsValid)[] RequiredTags =
    [
        (DicomTag.PatientID, _ => true), // Any text is fine, because only the pseudonym is kept.
        (DicomTag.StudyInstanceUID, value => IsValidFor(DicomVR.UI, value)),
        (DicomTag.SeriesInstanceUID, value => IsValidFor(DicomVR.UI, value)),
        (DicomTag.SOPInstanceUID, value => IsValidFor(DicomVR.UI, value)),
        (DicomTag.Modality, value => IsValidFor(DicomVR.CS, value)),
    ];

    private enum ValueState { Missing, Invalid, Present }

    private static (ValueState State, string Value) ReadSingleValue(DicomDataset dataset, DicomTag tag)
    {
        if (!dataset.Contains(tag))
        {
            return (ValueState.Missing, "");
        }

        // A sequence, or more than one value, is not allowed for any of the tags read here.
        var element = dataset.GetDicomItem<DicomItem>(tag) as DicomElement;
        if (element is null || element.Count > 1)
        {
            return (ValueState.Invalid, "");
        }

        var value = element.Count == 0 ? "" : element.Get<string>(0)?.Trim() ?? "";
        return value.Length == 0 ? (ValueState.Missing, "") : (ValueState.Present, value);
    }

    /// <summary>An invalid optional value stays empty and adds a warning with the tag name (REQ-001).</summary>
    private static T? ReadOptional<T>(
        DicomDataset dataset, DicomTag tag, Func<string, T?> parse, List<string> warnings)
        where T : struct
    {
        var (state, value) = ReadSingleValue(dataset, tag);
        if (state == ValueState.Missing)
        {
            return null;
        }

        var parsed = state == ValueState.Present ? parse(value) : null;
        if (parsed is null)
        {
            warnings.Add(InvalidOptionalTag(tag));
        }

        return parsed;
    }

    private static string? ReadOptionalText(DicomDataset dataset, DicomTag tag, DicomVR vr, List<string> warnings)
    {
        var (state, value) = ReadSingleValue(dataset, tag);
        if (state == ValueState.Missing)
        {
            return null;
        }

        if (state == ValueState.Present && IsValidFor(vr, value))
        {
            return value;
        }

        warnings.Add(InvalidOptionalTag(tag));
        return null;
    }

    private static DateOnly? ParseDate(string value) =>
        DateOnly.TryParseExact(value, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;

    private static int? ParsePositiveInt(string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number > 0
            ? number
            : null;

    private static decimal? ParsePositiveDecimal(string value) =>
        decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && number > 0
            ? number
            : null;

    /// <summary>Checks length and characters against the DICOM data type (value representation).</summary>
    private static bool IsValidFor(DicomVR vr, string value)
    {
        try
        {
            vr.ValidateString(value);
            return true;
        }
        catch (DicomValidationException)
        {
            return false;
        }
    }

    private static string InvalidOptionalTag(DicomTag tag) => $"Optional tag invalid: {NameOf(tag)}";

    private static string NameOf(DicomTag tag) => tag.DictionaryEntry.Keyword;
}
