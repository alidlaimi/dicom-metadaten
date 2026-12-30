using System.ComponentModel;
using Dicom.Core;
using Dicom.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace Dicom.Api.Controllers;

[ApiController]
[Route("api/imports")]
public class ImportsController(ImportService importService) : ControllerBase
{
    public const int MaximumFileCount = 100;
    public const int MaximumFileSize = 20 * 1024 * 1024;
    public const int MaximumRequestSize = 100 * 1024 * 1024;

    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaximumRequestSize)]
    // The high memory threshold keeps uploads in memory: they never reach a temporary file on disk.
    [RequestFormLimits(MultipartBodyLengthLimit = MaximumRequestSize, MemoryBufferThreshold = MaximumRequestSize)]
    [EndpointSummary("Imports uploaded DICOM files and returns a report")]
    [EndpointDescription("At most 100 files, 20 MB per file and 100 MB per request. A faulty file does not stop the others.")]
    [ProducesResponseType<ImportReport>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<ImportReport>> Import(
        [Description("One or more DICOM files")] List<IFormFile> files, CancellationToken cancellationToken)
    {
        if (files.Count is 0 or > MaximumFileCount)
        {
            ModelState.AddModelError(nameof(files), $"Between 1 and {MaximumFileCount} files are allowed.");
        }

        for (var index = 0; index < files.Count; index++)
        {
            if (files[index].Length > MaximumFileSize)
            {
                // The position is enough. The file name may contain a patient name.
                ModelState.AddModelError(
                    nameof(files), $"File {index + 1} is larger than {MaximumFileSize / 1024 / 1024} MB.");
            }
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        return await importService.ImportAsync(
            files.Select(file => new ImportSource(GetLabel(file.FileName), file.OpenReadStream)), cancellationToken);
    }

    /// <summary>Removes folders from the name. The result is shown in the report and never used as a path.</summary>
    private static string GetLabel(string fileName) => fileName[(fileName.LastIndexOfAny(['/', '\\']) + 1)..];
}
