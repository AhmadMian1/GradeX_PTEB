using GradeX.API.Security;
using GradeX.Application.Common;
using GradeX.Application.Features.Evaluation;
using GradeX.Domain.Evaluation;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GradeX.API.Controllers;

/// <summary>AI evaluation of handed-over answer books and the report of each. AI marks are recommendations; the examiner decides.</summary>
[ApiController, Route("api/evaluations"), Produces("application/json")]
public sealed class EvaluationsController(ISender mediator) : ControllerBase
{
    public sealed record ReviewAnswerRequest(ReadAnswerStatus Status, int? QuestionId, string? Transcript, string? Reason);

    [HttpGet, HasPermission(Permissions.EvaluationsView)]
    public Task<PagedResult<EvaluationListItemDto>> List([FromQuery] GetEvaluationsQuery query, CancellationToken ct) => mediator.Send(query, ct);

    /// <summary>Whether the AI service is set up, and how many books are at each stage.</summary>
    [HttpGet("service"), HasPermission(Permissions.EvaluationsView)]
    public Task<EvaluationServiceDto> Service([FromQuery] int? examinationId, [FromQuery] int? paperId, CancellationToken ct) =>
        mediator.Send(new GetEvaluationServiceQuery(examinationId, paperId), ct);

    /// <summary>When AI results go to a person.</summary>
    [HttpGet("settings"), HasPermission(Permissions.EvaluationsView, Permissions.EvaluationsConfigure)]
    public Task<EvaluationSettingsDto> Settings(CancellationToken ct) => mediator.Send(new GetEvaluationSettingsQuery(), ct);

    [HttpPut("settings"), HasPermission(Permissions.EvaluationsConfigure)]
    public async Task<IActionResult> SaveSettings(UpdateEvaluationSettingsCommand command, CancellationToken ct)
    {
        await mediator.Send(command, ct);
        return NoContent();
    }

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

    /// <summary>What the AI read in the book and which question it tied each answer to. Book code only, no candidate.</summary>
    [HttpGet("{answerBookId:int}/reading"), HasPermission(Permissions.EvaluationsView, Permissions.EvaluationsRun)]
    public Task<AnswerReadingDto> Reading(int answerBookId, CancellationToken ct) => mediator.Send(new GetAnswerReadingQuery(answerBookId), ct);

    /// <summary>An inside page with its barcode covered.</summary>
    [HttpGet("{answerBookId:int}/reading/pages/{number:int}"), HasPermission(Permissions.EvaluationsView, Permissions.EvaluationsRun), Produces("image/jpeg", "image/png")]
    public async Task<IActionResult> ReadingPage(int answerBookId, int number, CancellationToken ct)
    {
        var image = await mediator.Send(new GetReadingPageQuery(answerBookId, number), ct);
        return File(image.Content, image.ContentType);
    }

    /// <summary>Confirms, changes or sets aside one piece of writing. Every change is kept.</summary>
    [HttpPut("{answerBookId:int}/reading/answers/{readAnswerId:int}"), HasPermission(Permissions.EvaluationsRun)]
    public async Task<IActionResult> ReviewAnswer(int answerBookId, int readAnswerId, ReviewAnswerRequest r, CancellationToken ct)
    {
        await mediator.Send(new ReviewReadAnswerCommand(answerBookId, readAnswerId, r.Status, r.QuestionId, r.Transcript, r.Reason), ct);
        return NoContent();
    }

    /// <summary>Sends the confirmed answers to be marked by the AI. Nothing may wait for a decision.</summary>
    [HttpPost("{answerBookId:int}/reading/send"), HasPermission(Permissions.EvaluationsRun)]
    public async Task<IActionResult> SendForMarking(int answerBookId, CancellationToken ct)
    {
        await mediator.Send(new SendForMarkingCommand(answerBookId), ct);
        return NoContent();
    }

    public sealed record AcceptChecksRequest(string Reason);

    /// <summary>Accepts what the automated checks found, with a reason, so the book goes to Physical Examination Control.</summary>
    [HttpPost("{answerBookId:int}/accept-checks"), HasPermission(Permissions.EvaluationsRun)]
    public async Task<IActionResult> AcceptChecks(int answerBookId, AcceptChecksRequest r, CancellationToken ct)
    {
        await mediator.Send(new AcceptChecksCommand(answerBookId, r.Reason), ct);
        return NoContent();
    }
}

/// <summary>
/// Physical Examination Control: checks the AI's marks, then approves or rejects the book. Books are shown by code only,
/// without the candidate's name or roll number. Nobody decides on a book they scanned or evaluated.
/// </summary>
[ApiController, Route("api/marking"), Produces("application/json")]
public sealed class PhysicalControlController(ISender mediator) : ControllerBase
{
    public sealed record MarkRequest(decimal Marks, string? Reason, string? Feedback, int? RecommendationId);
    public sealed record ApproveMarksRequest(string? Comment);
    public sealed record RejectMarksRequest(string Reason);

    [HttpGet, HasPermission(Permissions.EvaluationsMark)]
    public Task<PagedResult<MarkingBookDto>> List([FromQuery] GetMarkingBooksQuery query, CancellationToken ct) => mediator.Send(query, ct);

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

    /// <summary>Approves the marks: they become final and are locked. Every question needs one. Super Admin only.</summary>
    [HttpPost("{answerBookId:int}/approve"), HasPermission(Permissions.EvaluationsApprove)]
    public async Task<object> Approve(int answerBookId, ApproveMarksRequest r, CancellationToken ct) =>
        new { totalMarks = await mediator.Send(new ApproveMarksCommand(answerBookId, r.Comment), ct) };

    /// <summary>Sends the book back for correction or a new evaluation, with the reason. Super Admin only.</summary>
    [HttpPost("{answerBookId:int}/reject"), HasPermission(Permissions.EvaluationsApprove)]
    public async Task<IActionResult> Reject(int answerBookId, RejectMarksRequest r, CancellationToken ct)
    {
        await mediator.Send(new RejectMarksCommand(answerBookId, r.Reason), ct);
        return NoContent();
    }
}
