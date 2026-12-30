using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using FellowOakDicom;

namespace Dicom.Core.Tests;

public class DicomMetadataReaderTests
{
    private const string ValidFile = "01-valid/study-01/series-1/instance-01.dcm";

    [Fact]
    [Trait("Requirement", "REQ-001")]
    public async Task ValidFile_ReturnsAllValues()
    {
        var result = await TestData.ReadAsync(ValidFile);

        Assert.True(result.IsSuccess, result.RejectionReason);
        Assert.Empty(result.Warnings);
        Assert.Equal("CT", result.Metadata.Modality);
        Assert.Equal("CHEST", result.Metadata.BodyPartExamined);
        Assert.Equal(new DateOnly(2025, 3, 10), result.Metadata.StudyDate);
        Assert.Equal("Synthetic CT Works", result.Metadata.Manufacturer);
        Assert.Equal(512, result.Metadata.Rows);
        Assert.Equal(512, result.Metadata.Columns);
        Assert.Equal(1.5m, result.Metadata.SliceThickness);
    }

    [Fact]
    [Trait("Requirement", "REQ-001")]
    public async Task MissingOptionalValues_StayEmptyWithoutWarning()
    {
        var result = await TestData.ReadAsync("01-valid/study-08/series-1/instance-01.dcm");

        Assert.True(result.IsSuccess, result.RejectionReason);
        Assert.Null(result.Metadata.StudyDate);
        Assert.Null(result.Metadata.BodyPartExamined);
        Assert.Empty(result.Warnings);
    }

    [Theory]
    [Trait("Requirement", "REQ-001")]
    [Trait("Requirement", "REQ-014")]
    [InlineData("StudyDate", "20251399")]
    [InlineData("StudyDate", "Muster^Max")]
    [InlineData("BodyPartExamined", "Muster^Max")]
    [InlineData("Manufacturer", "A manufacturer name that is longer than the 64 characters allowed here")]
    [InlineData("SliceThickness", "abc")]
    [InlineData("SliceThickness", "-1")]
    public async Task InvalidOptionalValue_StaysEmptyAndAddsWarningWithoutValue(string keyword, string value)
    {
        var tag = DicomDictionary.Default[keyword];
        var dataset = CreateValidDataset();
        dataset.AddOrUpdate(tag, value);

        var result = await ReadAsync(dataset);

        Assert.True(result.IsSuccess, result.RejectionReason);
        Assert.Equal([$"Optional tag invalid: {keyword}"], result.Warnings);
        Assert.Null(typeof(InstanceMetadata).GetProperty(keyword)!.GetValue(result.Metadata));
        Assert.DoesNotContain(value, ToJson(result));
    }

    [Fact]
    [Trait("Requirement", "REQ-001")]
    public async Task ZeroRowsAndColumns_AreInvalid()
    {
        var dataset = CreateValidDataset();
        dataset.AddOrUpdate(DicomTag.Rows, (ushort)0);
        dataset.AddOrUpdate(DicomTag.Columns, (ushort)0);

        var result = await ReadAsync(dataset);

        Assert.True(result.IsSuccess, result.RejectionReason);
        Assert.Null(result.Metadata.Rows);
        Assert.Null(result.Metadata.Columns);
        Assert.Equal(["Optional tag invalid: Rows", "Optional tag invalid: Columns"], result.Warnings);
    }

    [Theory]
    [Trait("Requirement", "REQ-004")]
    [InlineData("missing-patient-id", "PatientID")]
    [InlineData("missing-study-instance-uid", "StudyInstanceUID")]
    [InlineData("missing-series-instance-uid", "SeriesInstanceUID")]
    [InlineData("missing-sop-instance-uid", "SOPInstanceUID")]
    [InlineData("missing-modality", "Modality")]
    public async Task MissingRequiredTag_IsRejectedWithTagName(string fileName, string keyword)
    {
        var result = await TestData.ReadAsync($"02-faulty/{fileName}.dcm");

        Assert.False(result.IsSuccess);
        Assert.Equal($"Required tag missing: {keyword}", result.RejectionReason);
    }

    [Theory]
    [Trait("Requirement", "REQ-004")]
    [InlineData("PatientID")]
    [InlineData("StudyInstanceUID")]
    [InlineData("SeriesInstanceUID")]
    [InlineData("SOPInstanceUID")]
    [InlineData("Modality")]
    public async Task EmptyRequiredTag_IsRejected(string keyword)
    {
        var dataset = CreateValidDataset();

        var result = await ReadAsync(dataset, DicomDictionary.Default[keyword], "");

        Assert.Equal($"Required tag missing: {keyword}", result.RejectionReason);
    }

    [Theory]
    [Trait("Requirement", "REQ-004")]
    [Trait("Requirement", "REQ-014")]
    [InlineData("StudyInstanceUID")]
    [InlineData("SeriesInstanceUID")]
    [InlineData("SOPInstanceUID")]
    [InlineData("Modality")]
    public async Task InvalidRequiredValue_IsRejectedWithoutValue(string keyword)
    {
        var dataset = CreateValidDataset();

        var result = await ReadAsync(dataset, DicomDictionary.Default[keyword], "Muster^Max");

        Assert.Equal($"Required tag invalid: {keyword}", result.RejectionReason);
    }

    [Fact]
    [Trait("Requirement", "REQ-004")]
    public async Task FileWithoutDicomContent_IsRejected()
    {
        var result = await TestData.ReadAsync("02-faulty/not-a-dicom-file.dcm");

        Assert.False(result.IsSuccess);
        Assert.Equal("Not a readable DICOM file", result.RejectionReason);
    }

    [Fact]
    [Trait("Requirement", "REQ-008")]
    public async Task UidsAndStudyDate_AreUnchanged()
    {
        foreach (var entry in TestData.ReadManifest().Where(entry => entry.Expected == "imported"))
        {
            var original = (await DicomFile.OpenAsync(Path.Combine(TestData.Root, entry.Path))).Dataset;
            var result = await TestData.ReadAsync(entry.Path);

            Assert.True(result.IsSuccess, result.RejectionReason);
            Assert.Equal(original.GetString(DicomTag.StudyInstanceUID), result.Metadata.StudyInstanceUid);
            Assert.Equal(original.GetString(DicomTag.SeriesInstanceUID), result.Metadata.SeriesInstanceUid);
            Assert.Equal(original.GetString(DicomTag.SOPInstanceUID), result.Metadata.SopInstanceUid);
            Assert.Equal(
                original.GetSingleValueOrDefault<string?>(DicomTag.StudyDate, null),
                result.Metadata.StudyDate?.ToString("yyyyMMdd"));
        }
    }

    /// <summary>The central privacy proof: no identifying value of any test file appears in any result.</summary>
    [Fact]
    [Trait("Requirement", "REQ-002")]
    [Trait("Requirement", "REQ-014")]
    public async Task NoIdentifyingValue_AppearsInAnyResult()
    {
        var identifyingValues = new HashSet<string>();
        var results = new StringBuilder();
        foreach (var entry in TestData.ReadManifest())
        {
            results.AppendLine(ToJson(await TestData.ReadAsync(entry.Path)));

            if (entry.Reason != "Not a readable DICOM file")
            {
                var file = await DicomFile.OpenAsync(Path.Combine(TestData.Root, entry.Path));
                CollectIdentifyingValues(file.Dataset, identifyingValues);
            }
        }

        // Guards against a test that passes only because it searched for nothing.
        Assert.Superset(
            new HashSet<string>
            {
                "Muster", "Max", "Jürg", "TEST-0001", "OLD-TEST-0001", "19700115",
                "Musterstrasse 1, 0000 Musterhausen", "Spital Musterhausen", "Zuweiser", "ACC-0001",
                "Kontrolle Muster Max",
            },
            identifyingValues);
        Assert.Contains("CHEST", results.ToString());
        Assert.All(identifyingValues, value => Assert.DoesNotContain(value, results.ToString()));
    }

    [Fact]
    [Trait("Requirement", "REQ-006")]
    public async Task TagsOutsideTheAllowList_DoNotChangeTheResult()
    {
        var expected = await ReadAsync(CreateValidDataset());
        var dataset = CreateValidDataset();
        dataset.Add(DicomTag.PatientComments, "Muster^Max");
        dataset.Add(DicomTag.StationName, "Muster^Max");
        dataset.Add(DicomTag.OtherPatientIDsSequence, new DicomDataset { { DicomTag.PatientID, "OLD-1" } });
        dataset.Add(new DicomLongString(
            new DicomTag(0x0019, 0x1001, DicomDictionary.Default.GetPrivateCreator("TEST")), "Muster^Max"));

        var actual = await ReadAsync(dataset);

        Assert.Equal(ToJson(expected), ToJson(actual));
    }

    /// <summary>A new field in the result needs a deliberate change here and in docs/anforderungen.md.</summary>
    [Fact]
    [Trait("Requirement", "REQ-006")]
    public void Metadata_HasExactlyTheAllowedFields()
    {
        string[] allowed =
        [
            "PatientPseudonym", "StudyInstanceUid", "SeriesInstanceUid", "SopInstanceUid", "Modality",
            "BodyPartExamined", "StudyDate", "Manufacturer", "Rows", "Columns", "SliceThickness",
        ];

        Assert.Equal(allowed.Order(), typeof(InstanceMetadata).GetProperties().Select(p => p.Name).Order());
    }

    private static void CollectIdentifyingValues(DicomDataset dataset, HashSet<string> values)
    {
        // PatientSex is left out: a single letter would match by accident. The allow list test covers it.
        DicomTag[] tags =
        [
            DicomTag.PatientID, DicomTag.PatientName, DicomTag.PatientBirthDate, DicomTag.PatientAddress,
            DicomTag.InstitutionName, DicomTag.ReferringPhysicianName, DicomTag.AccessionNumber,
            DicomTag.StudyDescription,
        ];
        foreach (var tag in tags.Where(dataset.Contains))
        {
            var value = dataset.GetString(tag);
            values.Add(value);
            // Also search for first and last name separately.
            values.UnionWith(value.Split('^', StringSplitOptions.RemoveEmptyEntries));
        }

        if (dataset.TryGetSequence(DicomTag.OtherPatientIDsSequence, out var sequence))
        {
            foreach (var item in sequence)
            {
                CollectIdentifyingValues(item, values);
            }
        }
    }

    private static DicomDataset CreateValidDataset()
    {
        // NotValidated allows invalid values, as they occur in real files.
        var dataset = new DicomDataset().NotValidated();
        dataset.Add(DicomTag.SOPClassUID, DicomUID.CTImageStorage);
        dataset.Add(DicomTag.SOPInstanceUID, "1.2.3.1");
        dataset.Add(DicomTag.StudyInstanceUID, "1.2.3.2");
        dataset.Add(DicomTag.SeriesInstanceUID, "1.2.3.3");
        dataset.Add(DicomTag.PatientID, "TEST-0001");
        dataset.Add(DicomTag.Modality, "CT");
        return dataset;
    }

    private static async Task<DicomReadResult> ReadAsync(
        DicomDataset dataset, DicomTag? tagToChange = null, string newValue = "")
    {
        // The change happens after DicomFile has copied the UIDs into the file header.
        var file = new DicomFile(dataset);
        if (tagToChange is not null)
        {
            file.Dataset.NotValidated().AddOrUpdate(tagToChange, newValue);
        }

        using var stream = new MemoryStream();
        await file.SaveAsync(stream);
        stream.Position = 0;
        return await new DicomMetadataReader(new Pseudonymizer(TestData.Salt)).ReadAsync(stream);
    }

    private static string ToJson(DicomReadResult result) =>
        // Keeps umlauts readable, so that a search for "Jürg" really works.
        JsonSerializer.Serialize(result, new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
}
