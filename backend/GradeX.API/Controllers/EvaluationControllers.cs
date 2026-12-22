using GradeX.API.Security;
using GradeX.Application.Common;
using GradeX.Application.Features.Evaluation;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GradeX.API.Controllers;

/// <summary>AI evaluation of handed-over answer books and the report of each. AI marks are recommendations; the examiner decides.</summary>
[ApiController, Route("api/evaluations"), Produces("application/json")]
public sealed class EvaluationsController(ISender mediator) : ControllerBase
{
    [HttpGet, HasPermission(Permissions.EvaluationsView)]
    public Task<PagedResult<EvaluationListItemDto>> List([FromQuery] GetEvaluationsQuery query, CancellationToken ct) => mediator.Send(query, ct);

    /// <summary>Whether the AI service is set up, and how many books are at each stage.</summary>
    [HttpGet("service"), HasPermission(Permissions.EvaluationsView)]
    public Task<EvaluationServiceDto> Service(CancellationToken ct) => mediator.Send(new GetEvaluationServiceQuery(), ct);

    /// <summary>Evaluates every handed-over book that has not been evaluated yet.</summary>
    [HttpPost("run-waiting"), HasPermission(Permissions.EvaluationsRun)]
    public async Task<object> RunWaiting([FromQuery] int? paperId, CancellationToken ct) => new { queued = await mediator.Send(new EvaluateWaitingBooksCommand(paperId), ct) };

    /// <summary>Evaluates one book, or evaluates it again before its marking has started.</summary>
    [HttpPost("{answerBookId:int}/run"), HasPermission(Permissions.EvaluationsRun)]
    public async Task<IActionResult> Run(int answerBookId, CancellationToken ct)
    {
        await mediator.Send(new RequestEvaluationCommand(answerBookId), ct);
        return NoContent();
    }

    /// <summary>Question-wise marks, feedback and total of one student's answer book. Provisional until published.</summary>
    [HttpGet("{answerBookId:int}/report"), HasPermission(Permissions.EvaluationsView)]
    public Task<EvaluationReportDto> Report(int answerBookId, CancellationToken ct) => mediator.Send(new GetEvaluationReportQuery(answerBookId), ct);
}

/// <summary>The examiner's own marking. Books are shown by code only, without the candidate's name or roll number.</summary>
[ApiController, Route("api/marking"), Produces("application/json")]
public sealed class ExaminerMarkingController(ISender mediator) : ControllerBase
{
    public sealed record MarkRequest(decimal Marks, string? Reason, string? Feedback, int? RecommendationId);
    public sealed record SubmitMarksRequest(string? Comment);

    [HttpGet, HasPermission(Permissions.EvaluationsMark)]
    public Task<PagedResult<MarkingBookDto>> Mine([FromQuery] GetMyMarkingBooksQuery query, CancellationToken ct) => mediator.Send(query, ct);

    /// <summary>Questions with their answer key, rubric, AI recommendation and the mark given so far.</summary>
    [HttpGet("{answerBookId:int}"), HasPermission(Permissions.EvaluationsMark)]
    public Task<MarkingDto> Get(int answerBookId, CancellationToken ct) => mediator.Send(new GetMarkingQuery(answerBookId), ct);

    /// <summary>A scanned page with its barcode covered. The cover shows its writing lines only.</summary>
    [HttpGet("{answerBookId:int}/pages/{number:int}"), HasPermission(Permissions.EvaluationsMark), Produces("image/jpeg", "image/png")]
    public async Task<IActionResult> Page(int answerBookId, int number, CancellationToken ct)
    {
        var image = await mediator.Send(new GetMarkingPageQuery(answerBookId, number), ct);
        return File(image.Content, image.ContentType);
    }

    /// <summary>Confirms or changes the mark of one question. A mark that differs from the recommendation needs a reason.</summary>
    [HttpPut("{answerBookId:int}/questions/{questionId:int}"), HasPermission(Permissions.EvaluationsMark)]
    public async Task<IActionResult> Mark(int answerBookId, int questionId, MarkRequest r, CancellationToken ct)
    {
        await mediator.Send(new SaveMarkCommand(answerBookId, questionId, r.Marks, r.Reason, r.Feedback, r.RecommendationId), ct);
        return NoContent();
    }

    /// <summary>Submits and locks the marks. Every question needs one.</summary>
    [HttpPost("{answerBookId:int}/submit"), HasPermission(Permissions.EvaluationsMark)]
    public async Task<object> Submit(int answerBookId, SubmitMarksRequest r, CancellationToken ct) =>
        new { totalMarks = await mediator.Send(new SubmitMarksCommand(answerBookId, r.Comment), ct) };
}
