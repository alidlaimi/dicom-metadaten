using System.Collections.Concurrent;
using System.Text;
using Dicom.Core;
using Dicom.Core.Tests;
using FellowOakDicom;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Xunit.Abstractions;

namespace Dicom.Infrastructure.Tests;

[Collection(SqlServerCollection.Name)]
public sealed class ImportServiceTests(SqlServerFixture server, ITestOutputHelper output) : IAsyncLifetime
{
    private readonly string _folder = Directory.CreateTempSubdirectory("dicom-import-").FullName;
    private readonly ListLogger _logger = new();
    private TestDatabase _database = null!;

    public async Task InitializeAsync() => _database = await server.CreateDatabaseAsync();

    public Task DisposeAsync()
    {
        Directory.Delete(_folder, recursive: true);
        return Task.CompletedTask;
    }

    [Fact]
    [Trait("Requirement", "REQ-003")]
    [Trait("Requirement", "REQ-004")]
    [Trait("Requirement", "REQ-010")]
    [Trait("Requirement", "REQ-011")]
    public async Task TestData_ImportedTwice_GivesTheExpectedReportsAndNoDuplicates()
    {
        var first = await ImportAsync(TestData.Root);
        await AssertRowCountsAsync(studies: 8, series: 16, instances: 36);
        var second = await ImportAsync(TestData.Root);
        await AssertRowCountsAsync(studies: 8, series: 16, instances: 36);

        output.WriteLine(Format("First run", first));
        output.WriteLine(Format("Second run", second));

        Assert.Equal((36, 1, 8), (first.Imported, first.Skipped, first.Rejected));
        Assert.Equal((0, 37, 8), (second.Imported, second.Skipped, second.Rejected));
        // Every file has exactly the outcome and the reason that the manifest expects.
        Assert.Equal(
            TestData.ReadManifest()
                .Select(entry => (entry.Path, entry.Expected, entry.Reason))
                .OrderBy(entry => entry.Path, StringComparer.Ordinal),
            first.Files.Select(file => (file.FileName, file.Outcome.ToString().ToLowerInvariant(), file.Reason)));
    }

    [Fact]
    [Trait("Requirement", "REQ-002")]
    [Trait("Requirement", "REQ-006")]
    public async Task NoTextColumn_ContainsAnIdentifyingValue()
    {
        await ImportAsync(TestData.Root);

        await using var context = _database.CreateContext();
        var columns = await context.Database.SqlQuery<TextColumn>($"""
            SELECT c.TABLE_SCHEMA AS [Schema], c.TABLE_NAME AS [Table], c.COLUMN_NAME AS [Column]
            FROM INFORMATION_SCHEMA.COLUMNS c
            JOIN INFORMATION_SCHEMA.TABLES t ON t.TABLE_SCHEMA = c.TABLE_SCHEMA AND t.TABLE_NAME = c.TABLE_NAME
            WHERE t.TABLE_TYPE = 'BASE TABLE'
              AND c.DATA_TYPE IN ('char', 'varchar', 'nchar', 'nvarchar', 'text', 'ntext', 'xml')
            """).ToListAsync();

        var content = new StringBuilder();
        foreach (var column in columns)
        {
            // The names come from the database catalogue, not from user input.
            var sql = $"SELECT CAST([{column.Column}] AS nvarchar(max)) AS [Value] "
                + $"FROM [{column.Schema}].[{column.Table}] WHERE [{column.Column}] IS NOT NULL";
            content.AppendJoin('\n', await context.Database.SqlQueryRaw<string>(sql).ToListAsync()).Append('\n');
        }

        // Guards against a search that looks in the wrong place.
        Assert.Contains(columns, column => column is { Table: "Studies", Column: "PatientPseudonym" });
        Assert.Contains("Synthetic CT Works", content.ToString());
        Assert.All(
            await TestData.ReadIdentifyingValuesAsync(),
            value => Assert.DoesNotContain(value, content.ToString(), StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    [Trait("Requirement", "REQ-014")]
    public async Task ReportAndLog_ContainNoIdentifyingValues()
    {
        var report = await ImportAsync(TestData.Root);

        var text = string.Join('\n', _logger.Messages.Concat(
            report.Files.SelectMany(file => file.Warnings.Append(file.Reason ?? ""))));
        Assert.Contains("rejected: Required tag missing: PatientID", text);
        Assert.All(
            await TestData.ReadIdentifyingValuesAsync(),
            value => Assert.DoesNotContain(value, text, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(".dcm", string.Join('\n', _logger.Messages));
    }

    [Fact]
    [Trait("Requirement", "REQ-008")]
    public async Task StoredUidsAndStudyDates_MatchTheFiles()
    {
        await ImportAsync(TestData.Root);

        var expected = new List<(string, string, string, DateOnly?)>();
        foreach (var entry in TestData.ReadManifest().Where(entry => entry.Expected == "imported"))
        {
            var dataset = (await DicomFile.OpenAsync(Path.Combine(TestData.Root, entry.Path))).Dataset;
            var date = dataset.GetSingleValueOrDefault<string?>(DicomTag.StudyDate, null);
            expected.Add((
                dataset.GetString(DicomTag.SOPInstanceUID),
                dataset.GetString(DicomTag.SeriesInstanceUID),
                dataset.GetString(DicomTag.StudyInstanceUID),
                date is null ? null : DateOnly.ParseExact(date, "yyyyMMdd")));
        }

        await using var context = _database.CreateContext();
        var stored = await context.Instances.Include(i => i.Series.Study).ToListAsync();
        Assert.Equal(
            expected.Order(),
            stored.Select(i => (i.SopInstanceUid, i.Series.SeriesInstanceUid,
                i.Series.Study.StudyInstanceUid, i.Series.Study.StudyDate)).Order());
    }

    [Theory]
    [Trait("Requirement", "REQ-011")]
    [InlineData("PatientID", "TEST-0002", "Study belongs to a different patient")]
    [InlineData("StudyInstanceUID", "1.2.3.99", "Series belongs to a different study")]
    [InlineData("SeriesInstanceUID", "1.2.3.99", "Instance belongs to a different series")]
    public async Task KnownInstanceWithConflict_IsRejectedNotSkipped(string keyword, string value, string reason)
    {
        await WriteFileAsync("1.dcm");
        await WriteFileAsync("2.dcm", (DicomDictionary.Default[keyword], value));

        var report = await ImportAsync(_folder);

        Assert.Equal([ImportOutcome.Imported, ImportOutcome.Rejected], report.Files.Select(file => file.Outcome));
        Assert.Equal(reason, report.Files[1].Reason);
        await AssertRowCountsAsync(studies: 1, series: 1, instances: 1);
    }

    [Theory]
    [Trait("Requirement", "REQ-008")]
    [Trait("Requirement", "REQ-010")]
    [InlineData("StudyDate", "20250310", "20250311", "study")]
    [InlineData("StudyDate", "", "20250311", "study")]
    [InlineData("Modality", "CT", "MR", "series")]
    [InlineData("BodyPartExamined", "CHEST", "HEAD", "series")]
    [InlineData("Manufacturer", "First Works", "Second Works", "series")]
    public async Task DeviatingValue_KeepsTheFirstAndAddsWarningWithoutValue(
        string keyword, string firstValue, string secondValue, string level)
    {
        var tag = DicomDictionary.Default[keyword];
        await WriteFileAsync("1.dcm", (tag, firstValue));
        await WriteFileAsync("2.dcm", (DicomTag.SOPInstanceUID, "1.2.3.98"), (tag, secondValue));

        var report = await ImportAsync(_folder);

        Assert.Equal((2, 0, 0), (report.Imported, report.Skipped, report.Rejected));
        Assert.Empty(report.Files[0].Warnings);
        Assert.Equal([$"Value differs from the stored {level}: {keyword}"], report.Files[1].Warnings);

        await using var context = _database.CreateContext();
        var series = await context.Series.Include(s => s.Study).SingleAsync();
        var stored = keyword switch
        {
            "StudyDate" => series.Study.StudyDate?.ToString("yyyyMMdd") ?? "",
            "Modality" => series.Modality,
            "BodyPartExamined" => series.BodyPartExamined,
            _ => series.Manufacturer,
        };
        Assert.Equal(firstValue, stored);
    }

    [Fact]
    [Trait("Requirement", "REQ-001")]
    [Trait("Requirement", "REQ-010")]
    public async Task InvalidOptionalValue_AppearsInTheReport()
    {
        await WriteFileAsync("1.dcm", (DicomTag.StudyDate, "20251399"));

        var file = Assert.Single((await ImportAsync(_folder)).Files);

        Assert.Equal(ImportOutcome.Imported, file.Outcome);
        Assert.Equal(["Optional tag invalid: StudyDate"], file.Warnings);
    }

    [Fact]
    [Trait("Requirement", "REQ-010")]
    public async Task Files_AreProcessedInSortedOrder()
    {
        // Written in a different order. "a.DCM" also shows that the extension may be in capitals.
        foreach (var name in new[] { "c.dcm", "a/2.dcm", "B.dcm", "a/10.dcm", "a.DCM" })
        {
            await WriteFileAsync(name);
        }

        var report = await ImportAsync(_folder);

        Assert.Equal(["B.dcm", "a.DCM", "a/10.dcm", "a/2.dcm", "c.dcm"], report.Files.Select(file => file.FileName));
        Assert.Equal((1, 4, 0), (report.Imported, report.Skipped, report.Rejected));
    }

    /// <summary>One file has no DICOM content, or another program has locked it. The next file is still imported.</summary>
    [Theory]
    [Trait("Requirement", "REQ-009")]
    [InlineData(false, "Not a readable DICOM file")]
    [InlineData(true, "File could not be opened")]
    public async Task UnreadableFile_IsRejectedAndTheImportContinues(bool isLocked, string reason)
    {
        await WriteFileAsync("1.dcm");
        await WriteFileAsync("2.dcm");
        var unreadable = Path.Combine(_folder, "1.dcm");
        if (!isLocked)
        {
            await File.WriteAllTextAsync(unreadable, "This is not a DICOM file.");
        }

        await using var exclusive = isLocked
            ? new FileStream(unreadable, FileMode.Open, FileAccess.ReadWrite, FileShare.None)
            : null;

        var report = await ImportAsync(_folder);

        Assert.Equal((ImportOutcome.Rejected, reason), (report.Files[0].Outcome, report.Files[0].Reason));
        Assert.Equal(ImportOutcome.Imported, report.Files[1].Outcome);
    }

    [Fact]
    [Trait("Requirement", "REQ-001")]
    public async Task ExtremeSliceThickness_DoesNotStopTheImport()
    {
        await WriteFileAsync("1.dcm", (DicomTag.SliceThickness, "1e28"));

        Assert.Equal(1, (await ImportAsync(_folder)).Imported);
    }

    /// <summary>Forces the race: the other import saves the same file between our check and our save.</summary>
    [Theory]
    [Trait("Requirement", "REQ-003")]
    [Trait("Requirement", "REQ-011")]
    [InlineData("TEST-0001", ImportOutcome.Skipped, "SOP Instance UID already exists")]
    [InlineData("TEST-0002", ImportOutcome.Rejected, "Study belongs to a different patient")]
    public async Task ParallelImportWinsTheRace_FileIsCheckedAgain(
        string otherPatientId, ImportOutcome expected, string reason)
    {
        await WriteFileAsync("1.dcm");
        var otherFolder = Directory.CreateDirectory(Path.Combine(_folder, "..", Path.GetFileName(_folder) + "-other"));
        try
        {
            await WriteFileAsync(
                Path.Combine(otherFolder.FullName, "1.dcm"), (DicomTag.PatientID, otherPatientId));
            var race = new RunOnceBeforeSaving(async () =>
                Assert.Equal(1, (await ImportAsync(otherFolder.FullName)).Imported));

            var file = Assert.Single((await ImportAsync(_folder, race)).Files);

            Assert.True(race.HasRun);
            Assert.Equal((expected, reason), (file.Outcome, file.Reason));
            await AssertRowCountsAsync(studies: 1, series: 1, instances: 1);
        }
        finally
        {
            otherFolder.Delete(recursive: true);
        }
    }

    [Fact]
    [Trait("Requirement", "REQ-003")]
    public async Task FourParallelImports_AllFinishWithoutDuplicates()
    {
        var reports = await Task.WhenAll(
            Enumerable.Range(0, 4).Select(_ => Task.Run(() => ImportAsync(TestData.Root))));

        await AssertRowCountsAsync(studies: 8, series: 16, instances: 36);
        Assert.Equal(36, reports.Sum(report => report.Imported));
        Assert.All(reports, report =>
        {
            Assert.Equal(45, report.Files.Count);
            Assert.Equal(8, report.Rejected);
        });
    }

    [Fact]
    public async Task Migrations_MatchTheModel()
    {
        await using var context = _database.CreateContext();

        Assert.False(context.Database.HasPendingModelChanges());
    }

    private async Task<ImportReport> ImportAsync(string folder, params IInterceptor[] interceptors)
    {
        await using var context = _database.CreateContext(interceptors);
        var reader = new DicomMetadataReader(new Pseudonymizer(TestData.Salt));
        return await new ImportService(context, reader, _logger).ImportFolderAsync(folder);
    }

    /// <summary>Writes a valid synthetic file with the given changes.</summary>
    private async Task WriteFileAsync(string name, params (DicomTag Tag, string Value)[] changes)
    {
        var dataset = TestData.CreateValidDataset();
        foreach (var (tag, value) in changes)
        {
            dataset.AddOrUpdate(tag, value);
        }

        var path = Path.Combine(_folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await new DicomFile(dataset).SaveAsync(path);
    }

    private async Task AssertRowCountsAsync(int studies, int series, int instances)
    {
        await using var context = _database.CreateContext();
        Assert.Equal(
            (studies, series, instances),
            (await context.Studies.CountAsync(), await context.Series.CountAsync(), await context.Instances.CountAsync()));
    }

    private static string Format(string title, ImportReport report)
    {
        var text = new StringBuilder()
            .AppendLine($"{title}: {report.Imported} imported, {report.Skipped} skipped, {report.Rejected} rejected");
        var groups = report.Files.Where(file => file.Reason is not null).GroupBy(file => (file.Outcome, file.Reason));
        foreach (var group in groups)
        {
            var example = group.Count() == 1 ? group.First().FileName : $"{group.Count()} files";
            text.AppendLine($"  {group.Key.Outcome,-8} | {group.Key.Reason} | {example}");
        }

        return text.ToString();
    }

    private sealed record TextColumn(string Schema, string Table, string Column);

    private sealed class RunOnceBeforeSaving(Func<Task> action) : SaveChangesInterceptor
    {
        public bool HasRun { get; private set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!HasRun)
            {
                HasRun = true;
                await action();
            }

            return result;
        }
    }

    private sealed class ListLogger : ILogger<ImportService>
    {
        public ConcurrentQueue<string> Messages { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Messages.Enqueue(formatter(state, exception) + exception);
    }
}
