using System.Runtime.CompilerServices;
using System.Text.Json;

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

    private static string FindRoot([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "testdata"));
}

internal sealed record ManifestEntry(string Path, string Expected, string? Reason);
