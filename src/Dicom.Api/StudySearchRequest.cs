using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Dicom.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace Dicom.Api;

/// <summary>Query parameters of the study search. Invalid values lead to status 400 (REQ-013).</summary>
public class StudySearchRequest : IValidatableObject
{
    private const string DateFormat = "yyyy-MM-dd";

    [FromQuery(Name = "modality")]
    [MaxLength(16)]
    [Description("For example CT or MR")]
    public string? Modality { get; set; }

    [FromQuery(Name = "bodyPart")]
    [MaxLength(16)]
    [Description("For example CHEST. Together with modality, the same series has to match both.")]
    public string? BodyPart { get; set; }

    // Text instead of DateOnly: the automatic conversion would also accept ambiguous dates such as 03/04/2025.
    [FromQuery(Name = "dateFrom")]
    [Description("First study date, included, as yyyy-MM-dd")]
    public string? DateFrom { get; set; }

    [FromQuery(Name = "dateTo")]
    [Description("Last study date, included, as yyyy-MM-dd")]
    public string? DateTo { get; set; }

    [FromQuery(Name = "page")]
    [Range(1, 1_000_000)]
    public int Page { get; set; } = 1;

    [FromQuery(Name = "pageSize")]
    [Range(1, 100)]
    public int PageSize { get; set; } = 20;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var from = ParseDate(DateFrom);
        var to = ParseDate(DateTo);

        if (DateFrom is not null && from is null)
        {
            yield return new ValidationResult($"The date must have the format {DateFormat}.", ["dateFrom"]);
        }

        if (DateTo is not null && to is null)
        {
            yield return new ValidationResult($"The date must have the format {DateFormat}.", ["dateTo"]);
        }

        if (from > to)
        {
            yield return new ValidationResult("dateFrom must not be after dateTo.", ["dateFrom"]);
        }
    }

    public StudyFilter ToFilter() => new(Modality, BodyPart, ParseDate(DateFrom), ParseDate(DateTo));

    private static DateOnly? ParseDate(string? value) =>
        DateOnly.TryParseExact(value, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;
}
