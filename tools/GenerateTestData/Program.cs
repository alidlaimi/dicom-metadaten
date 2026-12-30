using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FellowOakDicom;

// Creates synthetic DICOM files. All persons are invented. No pixel data is written.
// The output is deterministic: the same code always produces the same UIDs and values.
// Usage: dotnet run --project tools/GenerateTestData [output directory]

var outputRoot = args.Length > 0 ? args[0] : "testdata";

Patient[] patients =
[
    new("TEST-0001", "Muster^Max", "19700115", "M"),
    new("TEST-0002", "Beispiel^Erika", "19850623", "F"),
    new("TEST-0003", "Testperson^Jürg", "19581201", "M"),
    new("TEST-0004", "Fiktiv^Anna", "19920830", "F"),
    new("TEST-0005", "Erfunden^Luca", "20010404", "O"),
];

// Each study has two series; the number is the count of instances per series.
Study[] studies =
[
    new(1, patients[0], "CT", "CHEST", "20250310", 3),
    new(2, patients[0], "MR", "HEAD", "20250912", 2),
    new(3, patients[1], "CT", "ABDOMEN", "20250422", 3),
    new(4, patients[1], "CT", "CHEST", "20260118", 2),
    new(5, patients[2], "MR", "KNEE", "20250605", 2),
    new(6, patients[2], "MR", "HEAD", "20260227", 2),
    new(7, patients[3], "CT", "HEAD", "20260514", 2),
    // Optional tags are missing on purpose. The files are still valid.
    new(8, patients[4], "MR", null, null, 2),
];

var manifest = new List<ManifestEntry>();

foreach (var study in studies)
{
    for (var series = 1; series <= 2; series++)
    {
        for (var instance = 1; instance <= study.InstancesPerSeries; instance++)
        {
            var path = $"01-valid/study-{study.Number:00}/series-{series}/instance-{instance:00}.dcm";
            await SaveAsync(CreateDataset(study, series, instance), path, "imported", null);
        }
    }
}

// Faulty files. The folder name sorts after "01-valid", so the originals are imported first.
var first = studies[0];

await SaveAsync(CreateDataset(first, 1, 1), "02-faulty/duplicate-instance.dcm",
    "skipped", "SOP Instance UID already exists");

await SaveWithoutAsync(DicomTag.PatientID, 101, "missing-patient-id");
await SaveWithoutAsync(DicomTag.StudyInstanceUID, 102, "missing-study-instance-uid");
await SaveWithoutAsync(DicomTag.SeriesInstanceUID, 103, "missing-series-instance-uid");
await SaveWithoutAsync(DicomTag.SOPInstanceUID, 104, "missing-sop-instance-uid");
await SaveWithoutAsync(DicomTag.Modality, 105, "missing-modality");

// Same study UID as study 1, but a different patient.
await SaveAsync(CreateDataset(first with { Patient = patients[1] }, 1, 99),
    "02-faulty/conflicting-patient.dcm", "rejected", "Study belongs to a different patient");

// Study 3 with its correct patient, but the series UID already belongs to study 1.
var conflictingSeries = CreateDataset(studies[2], 1, 99);
conflictingSeries.AddOrUpdate(DicomTag.SeriesInstanceUID, CreateUid("series/1/1"));
await SaveAsync(conflictingSeries, "02-faulty/conflicting-series.dcm",
    "rejected", "Series belongs to a different study");

const string notDicomPath = "02-faulty/not-a-dicom-file.dcm";
await File.WriteAllTextAsync(PrepareTarget(notDicomPath), "This is not a DICOM file.\n");
manifest.Add(new ManifestEntry(notDicomPath, "rejected", "Not a readable DICOM file"));

var json = JsonSerializer.Serialize(manifest, new JsonSerializerOptions(JsonSerializerDefaults.Web)
{
    WriteIndented = true,
    NewLine = "\n",
});
await File.WriteAllTextAsync(PrepareTarget("manifest.json"), json + "\n");

foreach (var group in manifest.GroupBy(entry => entry.Expected))
{
    Console.WriteLine($"{group.Key}: {group.Count()}");
}
Console.WriteLine($"total: {manifest.Count}");

async Task SaveWithoutAsync(DicomTag tag, int instance, string name)
{
    var dataset = CreateDataset(first, 1, instance);
    await SaveAsync(dataset, $"02-faulty/{name}.dcm", "rejected",
        $"Required tag missing: {tag.DictionaryEntry.Keyword}", tagToRemove: tag);
}

async Task SaveAsync(DicomDataset dataset, string path, string expected, string? reason, DicomTag? tagToRemove = null)
{
    // The tag is removed afterwards, because DicomFile needs the UIDs for the file header.
    var file = new DicomFile(dataset);
    if (tagToRemove is not null)
    {
        file.Dataset.Remove(tagToRemove);
    }

    await file.SaveAsync(PrepareTarget(path));
    manifest.Add(new ManifestEntry(path, expected, reason));
}

string PrepareTarget(string relativePath)
{
    var target = Path.Combine(outputRoot, relativePath);
    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
    return target;
}

static DicomDataset CreateDataset(Study study, int series, int instance)
{
    var isCt = study.Modality == "CT";
    var patient = study.Patient;

    var dataset = new DicomDataset
    {
        { DicomTag.SpecificCharacterSet, "ISO_IR 192" },
        { DicomTag.SOPClassUID, isCt ? DicomUID.CTImageStorage : DicomUID.MRImageStorage },
        { DicomTag.SOPInstanceUID, CreateUid($"instance/{study.Number}/{series}/{instance}") },
        { DicomTag.StudyInstanceUID, CreateUid($"study/{study.Number}") },
        { DicomTag.SeriesInstanceUID, CreateUid($"series/{study.Number}/{series}") },
        { DicomTag.Modality, study.Modality },
        { DicomTag.Manufacturer, isCt ? "Synthetic CT Works" : "Synthetic MR Works" },
        { DicomTag.SeriesNumber, series },
        { DicomTag.InstanceNumber, instance },
        { DicomTag.Rows, (ushort)(isCt ? 512 : 256) },
        { DicomTag.Columns, (ushort)(isCt ? 512 : 256) },
        { DicomTag.SliceThickness, series == 1 ? 1.5m : 5m },

        // Identifying values. None of them may ever reach the database.
        { DicomTag.PatientID, patient.Id },
        { DicomTag.PatientName, patient.Name },
        { DicomTag.PatientBirthDate, patient.BirthDate },
        { DicomTag.PatientSex, patient.Sex },
        { DicomTag.PatientAddress, "Musterstrasse 1, 0000 Musterhausen" },
        { DicomTag.InstitutionName, "Spital Musterhausen" },
        { DicomTag.ReferringPhysicianName, "Zuweiser^Petra" },
        { DicomTag.AccessionNumber, $"ACC-{study.Number:0000}" },
        // Free text and nested sequences are typical places for hidden patient data.
        { DicomTag.StudyDescription, $"Kontrolle {patient.Name.Replace('^', ' ')}" },
        {
            DicomTag.OtherPatientIDsSequence,
            new DicomDataset { { DicomTag.PatientID, $"OLD-{patient.Id}" } }
        },
    };

    var privateTag = new DicomTag(0x0019, 0x1001, DicomDictionary.Default.GetPrivateCreator("SYNTHETIC TEST"));
    dataset.Add(new DicomLongString(privateTag, patient.Name));

    if (study.BodyPart is not null)
    {
        dataset.Add(DicomTag.BodyPartExamined, study.BodyPart);
    }

    if (study.Date is not null)
    {
        dataset.Add(DicomTag.StudyDate, study.Date);
    }

    return dataset;
}

// Derives a UID of the form "2.25.<UUID as decimal number>" from a fixed text.
static DicomUID CreateUid(string seed)
{
    var bytes = SHA256.HashData(Encoding.UTF8.GetBytes("dicom-metadaten/" + seed))[..16];
    bytes[6] = (byte)((bytes[6] & 0x0F) | 0x80); // UUID version 8 (custom)
    bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80); // UUID variant
    var number = new BigInteger(bytes, isUnsigned: true, isBigEndian: true);
    return DicomUID.Parse("2.25." + number.ToString(CultureInfo.InvariantCulture));
}

record Patient(string Id, string Name, string BirthDate, string Sex);

record Study(int Number, Patient Patient, string Modality, string? BodyPart, string? Date, int InstancesPerSeries);

record ManifestEntry(string Path, string Expected, string? Reason);
