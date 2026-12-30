using Microsoft.EntityFrameworkCore;

namespace Dicom.Infrastructure;

public sealed record StudyFilter(string? Modality, string? BodyPart, DateOnly? DateFrom, DateOnly? DateTo);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public sealed record StudySummary(
    int Id, string StudyInstanceUid, string PatientPseudonym, DateOnly? StudyDate,
    IReadOnlyList<string> Modalities, IReadOnlyList<string> BodyParts, int SeriesCount, int InstanceCount);

public sealed record StudyDetail(
    int Id, string StudyInstanceUid, string PatientPseudonym, DateOnly? StudyDate,
    IReadOnlyList<SeriesSummary> Series);

public sealed record SeriesSummary(
    int Id, string SeriesInstanceUid, string Modality, string? BodyPartExamined, string? Manufacturer,
    int InstanceCount);

public sealed record InstanceSummary(
    int Id, string SopInstanceUid, int? Rows, int? Columns, decimal? SliceThickness);

/// <summary>All read access for the API. Returns plain records, never database entities.</summary>
public sealed class StudyQueries(DicomDbContext database)
{
    public async Task<PagedResult<StudySummary>> SearchAsync(
        StudyFilter filter, int page, int pageSize, CancellationToken cancellationToken)
    {
        IQueryable<Study> query = database.Studies;

        // One Any() for both filters: the same series has to match modality and body part (REQ-005).
        if (filter.Modality is not null || filter.BodyPart is not null)
        {
            query = query.Where(study => study.Series.Any(series =>
                (filter.Modality == null || series.Modality == filter.Modality)
                && (filter.BodyPart == null || series.BodyPartExamined == filter.BodyPart)));
        }

        if (filter.DateFrom is not null)
        {
            query = query.Where(study => study.StudyDate >= filter.DateFrom);
        }

        if (filter.DateTo is not null)
        {
            query = query.Where(study => study.StudyDate <= filter.DateTo);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            // The ID makes the order unique. Otherwise a study could appear on two pages or on none.
            .OrderByDescending(study => study.StudyDate).ThenByDescending(study => study.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(study => new
            {
                study.Id,
                study.StudyInstanceUid,
                study.PatientPseudonym,
                study.StudyDate,
                Series = study.Series
                    .Select(series => new { series.Modality, series.BodyPartExamined, Count = series.Instances.Count })
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(row => new StudySummary(
            row.Id, row.StudyInstanceUid, row.PatientPseudonym, row.StudyDate,
            row.Series.Select(series => series.Modality).Distinct().Order().ToList(),
            row.Series.Select(series => series.BodyPartExamined).OfType<string>().Distinct().Order().ToList(),
            row.Series.Count,
            row.Series.Sum(series => series.Count))).ToList();

        return new PagedResult<StudySummary>(items, page, pageSize, totalCount);
    }

    public Task<StudyDetail?> FindStudyAsync(int id, CancellationToken cancellationToken) =>
        database.Studies
            .Where(study => study.Id == id)
            .Select(study => new StudyDetail(
                study.Id, study.StudyInstanceUid, study.PatientPseudonym, study.StudyDate,
                study.Series
                    .OrderBy(series => series.Id)
                    .Select(series => new SeriesSummary(
                        series.Id, series.SeriesInstanceUid, series.Modality, series.BodyPartExamined,
                        series.Manufacturer, series.Instances.Count))
                    .ToList()))
            .SingleOrDefaultAsync(cancellationToken);

    /// <summary>Returns null if the series does not exist.</summary>
    public async Task<IReadOnlyList<InstanceSummary>?> FindInstancesAsync(
        int seriesId, CancellationToken cancellationToken)
    {
        if (!await database.Series.AnyAsync(series => series.Id == seriesId, cancellationToken))
        {
            return null;
        }

        return await database.Instances
            .Where(instance => instance.SeriesId == seriesId)
            .OrderBy(instance => instance.Id)
            .Select(instance => new InstanceSummary(
                instance.Id, instance.SopInstanceUid, instance.Rows, instance.Columns, instance.SliceThickness))
            .ToListAsync(cancellationToken);
    }
}
