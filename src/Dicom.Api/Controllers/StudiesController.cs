using Dicom.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace Dicom.Api.Controllers;

[ApiController]
public class StudiesController(StudyQueries queries) : ControllerBase
{
    [HttpGet("api/studies")]
    [EndpointSummary("Searches studies, newest first")]
    [ProducesResponseType<PagedResult<StudySummary>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PagedResult<StudySummary>>> Search(
        [FromQuery] StudySearchRequest request, CancellationToken cancellationToken) =>
        await queries.SearchAsync(request.ToFilter(), request.Page, request.PageSize, cancellationToken);

    [HttpGet("api/studies/{id}")]
    [EndpointSummary("Returns one study with its series")]
    [ProducesResponseType<StudyDetail>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<StudyDetail>> GetStudy(int id, CancellationToken cancellationToken)
    {
        var study = await queries.FindStudyAsync(id, cancellationToken);
        return study is null ? NotFound() : study;
    }

    [HttpGet("api/series/{id}/instances")]
    [EndpointSummary("Returns the instances of one series")]
    [ProducesResponseType<IReadOnlyList<InstanceSummary>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<InstanceSummary>>> GetInstances(
        int id, CancellationToken cancellationToken)
    {
        var instances = await queries.FindInstancesAsync(id, cancellationToken);
        return instances is null ? NotFound() : Ok(instances);
    }
}
