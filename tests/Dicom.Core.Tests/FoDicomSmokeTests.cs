using FellowOakDicom;

namespace Dicom.Core.Tests;

/// <summary>Proves that fo-dicom can write and read a DICOM file on this .NET version.</summary>
public class FoDicomSmokeTests
{
    [Fact]
    public async Task WrittenFile_CanBeReadBack()
    {
        var sopInstanceUid = DicomUID.Generate();
        var dataset = new DicomDataset
        {
            { DicomTag.SOPClassUID, DicomUID.CTImageStorage },
            { DicomTag.SOPInstanceUID, sopInstanceUid },
            { DicomTag.PatientName, "Muster^Max" },
            { DicomTag.Modality, "CT" },
        };

        using var stream = new MemoryStream();
        await new DicomFile(dataset).SaveAsync(stream);
        stream.Position = 0;

        var readBack = await DicomFile.OpenAsync(stream);

        Assert.Equal("CT", readBack.Dataset.GetSingleValue<string>(DicomTag.Modality));
        Assert.Equal(sopInstanceUid.UID, readBack.Dataset.GetSingleValue<string>(DicomTag.SOPInstanceUID));
    }
}
