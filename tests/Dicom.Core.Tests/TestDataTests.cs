using System.Runtime.CompilerServices;
using System.Text.Json;
using FellowOakDicom;

namespace Dicom.Core.Tests;

/// <summary>Checks the synthetic files in testdata/ themselves, because later tests rely on them.</summary>
public class TestDataTests
{
    private static readonly string Root = FindTestData();

    private static readonly DicomTag[] RequiredTags =
    [
        DicomTag.PatientID, DicomTag.StudyInstanceUID, DicomTag.SeriesInstanceUID,
        DicomTag.SOPInstanceUID, DicomTag.Modality,
    ];

    [Fact]
    public void Manifest_ListsExactlyTheExistingFiles()
    {
        var onDisk = Directory.EnumerateFiles(Root, "*.dcm", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(Root, file).Replace('\\', '/'));

        Assert.Equal(ReadManifest().Select(entry => entry.Path).Order(), onDisk.Order());
    }

    [Fact]
    public async Task ImportedFiles_HaveAllRequiredTagsAndUniqueInstanceUids()
    {
        var uids = new HashSet<string>();
        foreach (var entry in ReadManifest().Where(entry => entry.Expected == "imported"))
        {
            var dataset = (await DicomFile.OpenAsync(Path.Combine(Root, entry.Path))).Dataset;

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
        var file = await DicomFile.OpenAsync(Path.Combine(Root, "02-faulty", fileName + ".dcm"));

        var missing = RequiredTags.Where(tag => !file.Dataset.Contains(tag));

        Assert.Equal([missingKeyword], missing.Select(tag => tag.DictionaryEntry.Keyword));
    }

    private static ManifestEntry[] ReadManifest() =>
        JsonSerializer.Deserialize<ManifestEntry[]>(
            File.ReadAllText(Path.Combine(Root, "manifest.json")), JsonSerializerOptions.Web)!;

    private static string FindTestData([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "testdata"));

    private sealed record ManifestEntry(string Path, string Expected, string? Reason);
}
