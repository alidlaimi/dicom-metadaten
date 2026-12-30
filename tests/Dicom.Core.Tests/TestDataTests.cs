using FellowOakDicom;

namespace Dicom.Core.Tests;

/// <summary>Checks the synthetic files in testdata/ themselves, because later tests rely on them.</summary>
public class TestDataTests
{
    private static readonly DicomTag[] RequiredTags =
    [
        DicomTag.PatientID, DicomTag.StudyInstanceUID, DicomTag.SeriesInstanceUID,
        DicomTag.SOPInstanceUID, DicomTag.Modality,
    ];

    [Fact]
    public void Manifest_ListsExactlyTheExistingFiles()
    {
        var onDisk = Directory.EnumerateFiles(TestData.Root, "*.dcm", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(TestData.Root, file).Replace('\\', '/'));

        Assert.Equal(TestData.ReadManifest().Select(entry => entry.Path).Order(), onDisk.Order());
    }

    [Fact]
    public async Task ImportedFiles_HaveAllRequiredTagsAndUniqueInstanceUids()
    {
        var uids = new HashSet<string>();
        foreach (var entry in TestData.ReadManifest().Where(entry => entry.Expected == "imported"))
        {
            var dataset = (await DicomFile.OpenAsync(Path.Combine(TestData.Root, entry.Path))).Dataset;

            Assert.All(RequiredTags, tag => Assert.True(dataset.Contains(tag), $"{entry.Path}: {tag}"));
            Assert.True(uids.Add(dataset.GetString(DicomTag.SOPInstanceUID)), entry.Path);
        }

        Assert.NotEmpty(uids);
    }

    [Theory]
    [InlineData("missing-patient-id", "PatientID")]
    [InlineData("missing-study-instance-uid", "StudyInstanceUID")]
    [InlineData("missing-series-instance-uid", "SeriesInstanceUID")]
    [InlineData("missing-sop-instance-uid", "SOPInstanceUID")]
    [InlineData("missing-modality", "Modality")]
    public async Task FaultyFile_LacksExactlyTheNamedTag(string fileName, string missingKeyword)
    {
        var file = await DicomFile.OpenAsync(Path.Combine(TestData.Root, "02-faulty", fileName + ".dcm"));

        var missing = RequiredTags.Where(tag => !file.Dataset.Contains(tag));

        Assert.Equal([missingKeyword], missing.Select(tag => tag.DictionaryEntry.Keyword));
    }

    [Fact]
    public async Task ConflictingSeriesFile_DiffersOnlyInTheStudyOfTheSeries()
    {
        var conflicting = await OpenAsync("02-faulty/conflicting-series.dcm");
        var seriesOwner = await OpenAsync("01-valid/study-01/series-1/instance-01.dcm");
        var sameStudy = await OpenAsync("01-valid/study-03/series-1/instance-01.dcm");

        Assert.Equal(Text(seriesOwner, DicomTag.SeriesInstanceUID), Text(conflicting, DicomTag.SeriesInstanceUID));
        Assert.NotEqual(Text(seriesOwner, DicomTag.StudyInstanceUID), Text(conflicting, DicomTag.StudyInstanceUID));
        // The patient fits the study, so the series is the only conflict.
        Assert.Equal(Text(sameStudy, DicomTag.StudyInstanceUID), Text(conflicting, DicomTag.StudyInstanceUID));
        Assert.Equal(Text(sameStudy, DicomTag.PatientID), Text(conflicting, DicomTag.PatientID));
    }

    private static async Task<DicomDataset> OpenAsync(string relativePath) =>
        (await DicomFile.OpenAsync(Path.Combine(TestData.Root, relativePath))).Dataset;

    private static string Text(DicomDataset dataset, DicomTag tag) => dataset.GetString(tag);
}
