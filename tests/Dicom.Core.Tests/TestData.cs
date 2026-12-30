using System.Runtime.CompilerServices;
using System.Text.Json;
using FellowOakDicom;

namespace Dicom.Core.Tests;

/// <summary>Gives access to the synthetic files in testdata/.</summary>
internal static class TestData
{
    /// <summary>Not a secret: used for synthetic data in tests only.</summary>
    public const string Salt = "unit-test-salt-for-synthetic-data-only";

    public static readonly string Root = FindRoot();

    public static ManifestEntry[] ReadManifest() =>
        JsonSerializer.Deserialize<ManifestEntry[]>(
            File.ReadAllText(Path.Combine(Root, "manifest.json")), JsonSerializerOptions.Web)!;

    public static async Task<DicomReadResult> ReadAsync(string relativePath)
    {
        await using var stream = File.OpenRead(Path.Combine(Root, relativePath));
        return await new DicomMetadataReader(new Pseudonymizer(Salt)).ReadAsync(stream);
    }

    /// <summary>Collects every identifying value of all test files, names also in parts.</summary>
    public static async Task<HashSet<string>> ReadIdentifyingValuesAsync()
    {
        var values = new HashSet<string>();
        foreach (var entry in ReadManifest().Where(entry => entry.Reason != "Not a readable DICOM file"))
        {
            CollectIdentifyingValues((await DicomFile.OpenAsync(Path.Combine(Root, entry.Path))).Dataset, values);
        }

        // Guards against tests that pass only because they searched for nothing.
        Assert.Superset(
            new HashSet<string>
            {
                "Muster", "Max", "Jürg", "TEST-0001", "OLD-TEST-0001", "19700115",
                "Musterstrasse 1, 0000 Musterhausen", "Spital Musterhausen", "Zuweiser", "ACC-0001",
                "Kontrolle Muster Max",
            },
            values);
        return values;
    }

    public static DicomDataset CreateValidDataset()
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

    private static string FindRoot([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "testdata"));
}

internal sealed record ManifestEntry(string Path, string Expected, string? Reason);
