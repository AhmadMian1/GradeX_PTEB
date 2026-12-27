using GradeX.API.Security;
using GradeX.Application.Common;
using GradeX.Application.Features.Results;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GradeX.API.Controllers;

/// <summary>
/// Phase 5, stages 5.1 to 5.3: approved subject marks, candidate results compiled from them, and their validation.
/// Results are provisional (marks and percentage only) until the official PBTE rules are configured.
/// </summary>
[ApiController, Route("api/results"), Produces("application/json")]
public sealed class ResultsController(ISender mediator) : ControllerBase
{
    public sealed record CompileRequest(int ExaminationId, int? TechnologyId);
    public sealed record RecompileRequest(IReadOnlyList<int>? CandidateResultIds, byte[] RowVersion);
    public sealed record DiscardRequest(string Reason, byte[] RowVersion);

    /// <summary>Marks approved in Physical Examination Control, with their source book and approver.</summary>
    [HttpGet("approved-subject-marks"), HasPermission(Permissions.ResultsView)]
    public Task<PagedResult<ApprovedSubjectMarkDto>> ApprovedMarks([FromQuery] GetApprovedSubjectMarksQuery query, CancellationToken ct) => mediator.Send(query, ct);

    [HttpGet("examinations/{examinationId:int}/subject-progress"), HasPermission(Permissions.ResultsView)]
    public Task<IReadOnlyList<SubjectProgressDto>> Progress(int examinationId, [FromQuery] int? technologyId, CancellationToken ct) =>
        mediator.Send(new GetSubjectProgressQuery(examinationId, technologyId), ct);

    /// <summary>One registration's subjects as they would be compiled now.</summary>
    [HttpGet("registrations/{registrationId:int}/subject-marks"), HasPermission(Permissions.ResultsView)]
    public Task<CandidateResultDetailDto> RegistrationMarks(int registrationId, CancellationToken ct) => mediator.Send(new GetRegistrationSubjectMarksQuery(registrationId), ct);

    [HttpGet("batches"), HasPermission(Permissions.ResultsView)]
    public Task<PagedResult<ResultBatchListItemDto>> Batches([FromQuery] GetResultBatchesQuery query, CancellationToken ct) => mediator.Send(query, ct);

    /// <summary>Compiles results from approved marks and validates them. Returns the new batch id.</summary>
    [HttpPost("batches"), HasPermission(Permissions.ResultsCompile)]
    public async Task<IActionResult> Compile(CompileRequest r, CancellationToken ct)
    {
        var id = await mediator.Send(new CompileResultsCommand(r.ExaminationId, r.TechnologyId), ct);
        return CreatedAtAction(nameof(Batch), new { id }, new { id });
    }

    [HttpGet("batches/{id:int}"), HasPermission(Permissions.ResultsView)]
    public Task<ResultBatchDto> Batch(int id, CancellationToken ct) => mediator.Send(new GetResultBatchQuery(id), ct);

    [HttpGet("batches/{id:int}/candidates"), HasPermission(Permissions.ResultsView)]
    public Task<PagedResult<CandidateResultListItemDto>> Candidates(int id, [FromQuery] GetBatchCandidatesQuery query, CancellationToken ct) =>
        mediator.Send(query with { BatchId = id }, ct);

    [HttpGet("batches/{id:int}/candidates/{candidateResultId:int}"), HasPermission(Permissions.ResultsView)]
    public Task<CandidateResultDetailDto> Candidate(int id, int candidateResultId, CancellationToken ct) => mediator.Send(new GetCandidateResultQuery(id, candidateResultId), ct);

    /// <summary>What the newest validation run found.</summary>
    [HttpGet("batches/{id:int}/exceptions"), HasPermission(Permissions.ResultsView)]
    public Task<PagedResult<ResultExceptionDto>> Exceptions(int id, [FromQuery] GetBatchExceptionsQuery query, CancellationToken ct) =>
        mediator.Send(query with { BatchId = id }, ct);

    [HttpPost("batches/{id:int}/recompile"), HasPermission(Permissions.ResultsCompile)]
    public async Task<IActionResult> Recompile(int id, RecompileRequest r, CancellationToken ct)
    {
        await mediator.Send(new RecompileResultsCommand(id, r.CandidateResultIds, r.RowVersion), ct);
        return NoContent();
    }

    [HttpPost("batches/{id:int}/validate"), HasPermission(Permissions.ResultsCompile)]
    public async Task<IActionResult> Validate(int id, CancellationToken ct)
    {
        await mediator.Send(new ValidateResultsCommand(id), ct);
        return NoContent();
    }

    [HttpPost("batches/{id:int}/discard"), HasPermission(Permissions.ResultsCompile)]
    public async Task<IActionResult> Discard(int id, DiscardRequest r, CancellationToken ct)
    {
        await mediator.Send(new DiscardResultsCommand(id, r.Reason, r.RowVersion), ct);
        return NoContent();
    }

    /// <summary>The provisional results as CSV, marked as not official.</summary>
    [HttpGet("batches/{id:int}/export"), HasPermission(Permissions.ResultsCompile), Produces("text/csv")]
    public async Task<IActionResult> Export(int id, CancellationToken ct)
    {
        var file = await mediator.Send(new ExportBatchQuery(id), ct);
        return File(file.Content, file.ContentType, file.FileName);
    }
}
