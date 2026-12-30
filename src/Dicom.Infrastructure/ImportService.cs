using Dicom.Core;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Dicom.Infrastructure;

/// <summary>One file to import. The name is only a label for the report and is never used as a path.</summary>
public sealed record ImportSource(string Name, Func<Stream> Open);

/// <summary>Imports DICOM files into the database. Running it again does not create duplicates.</summary>
public sealed class ImportService(
    DicomDbContext database, DicomMetadataReader reader, ILogger<ImportService> logger)
{
    // A parallel import can win the race for the study, the series and the instance, once each.
    // The next attempt then finds all three. One more attempt is spare, for a deadlock.
    private const int MaximumAttempts = 5;

    /// <summary>
    /// Imports all *.dcm files of a folder and its subfolders, always in the same order.
    /// For internal use only: the API must never pass a path from a request (see ADR 002).
    /// </summary>
    public Task<ImportReport> ImportFolderAsync(string folder, CancellationToken cancellationToken = default)
    {
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            MatchCasing = MatchCasing.CaseInsensitive,
            // Nothing may be left out silently.
            AttributesToSkip = 0,
            IgnoreInaccessible = false,
        };
        var sources = Directory.EnumerateFiles(folder, "*.dcm", options)
            .Select(path => new ImportSource(
                Path.GetRelativePath(folder, path).Replace('\\', '/'), () => File.OpenRead(path)))
            .OrderBy(source => source.Name, StringComparer.Ordinal);

        return ImportAsync(sources, cancellationToken);
    }

    /// <summary>Imports the files in the given order. Folder import and upload both end up here.</summary>
    public async Task<ImportReport> ImportAsync(
        IEnumerable<ImportSource> sources, CancellationToken cancellationToken = default)
    {
        var results = new List<ImportFileResult>();
        foreach (var source in sources)
        {
            var result = await ImportFileAsync(source, cancellationToken);
            results.Add(result);

            // File names may contain patient names, so the log shows only the position (REQ-014).
            if (result.Outcome == ImportOutcome.Rejected)
            {
                logger.LogWarning("File {Number} rejected: {Reason}", results.Count, result.Reason);
            }
        }

        var report = new ImportReport(results);
        logger.LogInformation(
            "Import finished: {Imported} imported, {Skipped} skipped, {Rejected} rejected",
            report.Imported, report.Skipped, report.Rejected);
        return report;
    }

    private async Task<ImportFileResult> ImportFileAsync(ImportSource source, CancellationToken cancellationToken)
    {
        DicomReadResult readResult;
        try
        {
            await using var stream = source.Open();
            readResult = await reader.ReadAsync(stream, cancellationToken);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new ImportFileResult(source.Name, ImportOutcome.Rejected, "File could not be opened", []);
        }

        if (!readResult.IsSuccess)
        {
            return new ImportFileResult(source.Name, ImportOutcome.Rejected, readResult.RejectionReason, []);
        }

        var stored = await StoreAsync(readResult.Metadata, cancellationToken);
        return new ImportFileResult(
            source.Name, stored.Outcome, stored.Reason, [.. readResult.Warnings, .. stored.Warnings]);
    }

    private async Task<StoreResult> StoreAsync(InstanceMetadata metadata, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            // Forget the previous file or attempt, so that the checks see the current database.
            database.ChangeTracker.Clear();
            try
            {
                return await TryStoreAsync(metadata, cancellationToken);
            }
            catch (DbUpdateException exception)
                when (attempt < MaximumAttempts && IsCausedByParallelImport(exception))
            {
                // Another import was faster. Check again: the file may now be a duplicate or a conflict.
            }
        }
    }

    private async Task<StoreResult> TryStoreAsync(InstanceMetadata metadata, CancellationToken cancellationToken)
    {
        // The order matters during a parallel import: study, series and instance are saved together.
        // So if the instance is found here, the later queries are sure to find its series and study.
        var instance = await database.Instances.Include(i => i.Series)
            .SingleOrDefaultAsync(i => i.SopInstanceUid == metadata.SopInstanceUid, cancellationToken);
        var series = await database.Series.Include(s => s.Study)
            .SingleOrDefaultAsync(s => s.SeriesInstanceUid == metadata.SeriesInstanceUid, cancellationToken);
        var study = await database.Studies
            .SingleOrDefaultAsync(s => s.StudyInstanceUid == metadata.StudyInstanceUid, cancellationToken);

        // Conflicts come first (REQ-011). A known instance with another patient is rejected, not skipped.
        if (study is not null && study.PatientPseudonym != metadata.PatientPseudonym)
        {
            return StoreResult.Rejected("Study belongs to a different patient");
        }

        if (series is not null && series.Study.StudyInstanceUid != metadata.StudyInstanceUid)
        {
            return StoreResult.Rejected("Series belongs to a different study");
        }

        if (instance is not null && instance.Series.SeriesInstanceUid != metadata.SeriesInstanceUid)
        {
            return StoreResult.Rejected("Instance belongs to a different series");
        }

        var warnings = FindDeviations(metadata, study, series);

        // Duplicates come second (REQ-003).
        if (instance is not null)
        {
            return new StoreResult(ImportOutcome.Skipped, "SOP Instance UID already exists", warnings);
        }

        study ??= new Study
        {
            StudyInstanceUid = metadata.StudyInstanceUid,
            PatientPseudonym = metadata.PatientPseudonym,
            StudyDate = metadata.StudyDate,
        };
        series ??= new Series
        {
            SeriesInstanceUid = metadata.SeriesInstanceUid,
            Modality = metadata.Modality,
            BodyPartExamined = metadata.BodyPartExamined,
            Manufacturer = metadata.Manufacturer,
            Study = study,
        };
        // Adding the instance also adds a new series and a new study, all in one transaction.
        database.Instances.Add(new Instance
        {
            SopInstanceUid = metadata.SopInstanceUid,
            Rows = metadata.Rows,
            Columns = metadata.Columns,
            SliceThickness = metadata.SliceThickness,
            Series = series,
        });
        await database.SaveChangesAsync(cancellationToken);

        return new StoreResult(ImportOutcome.Imported, null, warnings);
    }

    /// <summary>The stored value stays. The warning names the tag, but not the value (REQ-008).</summary>
    private static List<string> FindDeviations(InstanceMetadata metadata, Study? study, Series? series)
    {
        var warnings = new List<string>();
        if (study is not null)
        {
            Compare("study", nameof(metadata.StudyDate), study.StudyDate, metadata.StudyDate);
        }

        if (series is not null)
        {
            Compare("series", nameof(metadata.Modality), series.Modality, metadata.Modality);
            Compare("series", nameof(metadata.BodyPartExamined), series.BodyPartExamined, metadata.BodyPartExamined);
            Compare("series", nameof(metadata.Manufacturer), series.Manufacturer, metadata.Manufacturer);
        }

        return warnings;

        void Compare(string level, string tagName, object? stored, object? inFile)
        {
            if (inFile is not null && !inFile.Equals(stored))
            {
                warnings.Add($"Value differs from the stored {level}: {tagName}");
            }
        }
    }

    /// <summary>2601 and 2627: unique index violated. 1205: chosen as deadlock victim.</summary>
    private static bool IsCausedByParallelImport(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 or 1205 };

    private sealed record StoreResult(ImportOutcome Outcome, string? Reason, IReadOnlyList<string> Warnings)
    {
        public static StoreResult Rejected(string reason) => new(ImportOutcome.Rejected, reason, []);
    }
}
