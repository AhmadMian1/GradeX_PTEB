using GradeX.API.Security;
using GradeX.Application.Common;
using GradeX.Application.Features.Checking;
using GradeX.Application.Features.FrontPages;
using GradeX.Application.Features.Scanning;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GradeX.API.Controllers;

/// <summary>
/// The three-step checking flow, driven by the roll number (user decision, 2026-12-30): 1. scan and confirm the front page,
/// 2. upload the subject's question paper as the reference, 3. upload the inside pages and send them for AI checking. Then an
/// Exam Admin checks the marks and a Super Admin approves them.
/// </summary>
[ApiController, Route("api/workflow"), Produces("application/json")]
public sealed class WorkflowController(ISender mediator) : ControllerBase
{
    private const long MaximumPages = CheckingRules.MaximumPagesBytes + 1024 * 1024;

    public sealed record WorkflowFrontPageRequest(IReadOnlyList<FrontPageFieldInput> Fields, bool SameRollAndSubjectAccepted, byte[] RowVersion);
    public sealed record WorkflowPaperRequest(IReadOnlyList<CheckingQuestionInput> Questions, string? Instructions, byte[] RowVersion);
    public sealed record WorkflowRowVersionRequest(byte[] RowVersion);
    public sealed record WorkflowReasonRequest(string? Reason, byte[] RowVersion);
    public sealed record WorkflowPageOrderRequest(IReadOnlyList<int> PageIds, byte[] RowVersion);
    public sealed record WorkflowMarksRequest(IReadOnlyList<CheckedMarkInput> Marks, byte[] RowVersion);
    public sealed record WorkflowSendBackRequest(bool ForReevaluation, string Reason, byte[] RowVersion);

    // Step 1: the front page.

    /// <summary>Uploads one JPG or PNG front page and reads it on this server. Returns the front page to review.</summary>
    [HttpPost("front-page"), HasPermission(Permissions.CheckingUpload), RequestSizeLimit(FrontPageRules.MaximumBytes + 65536), ProducesResponseType<FrontPageDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> UploadFrontPage(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0) throw new BusinessRuleException("Choose an image of the front page.");
        if (file.Length > FrontPageRules.MaximumBytes) throw new BusinessRuleException("The image is larger than 15 MB. Scan it at 200 to 300 dpi and try again.");
        var result = await mediator.Send(new UploadFrontPageCommand(new UploadFileInput(file.FileName, await ReadAsync(file, ct))), ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    /// <summary>Saves and locks the confirmed front page and opens its answer book, keyed by roll number and subject code. 400 lists problems by detail.</summary>
    [HttpPost("front-page/{id:int}/confirm"), HasPermission(Permissions.CheckingUpload)]
    public Task<SubmissionDto> ConfirmFrontPage(int id, WorkflowFrontPageRequest r, CancellationToken ct) =>
        mediator.Send(new ConfirmWorkflowFrontPageCommand(id, r.Fields, r.SameRollAndSubjectAccepted, r.RowVersion), ct);

    /// <summary>Opens an answer book for a front page saved earlier.</summary>
    [HttpPost("front-page/{id:int}/start"), HasPermission(Permissions.CheckingUpload)]
    public Task<SubmissionDto> Start(int id, CancellationToken ct) => mediator.Send(new StartSubmissionCommand(id), ct);

    /// <summary>The answer book open for a front page; 404 when none is.</summary>
    [HttpGet("front-page/{id:int}/submission"), HasPermission(Permissions.CheckingView)]
    public Task<SubmissionDto> SubmissionOf(int id, CancellationToken ct) => mediator.Send(new GetSubmissionByFrontPageQuery(id), ct);

    // Step 2: the question paper of the subject.

    /// <summary>The question paper used for a subject and examination, or 204 when there is none yet.</summary>
    [HttpGet("question-paper/{subjectCode}"), HasPermission(Permissions.CheckingView)]
    public async Task<IActionResult> FindPaper(string subjectCode, [FromQuery] string? examinationName, CancellationToken ct) =>
        await mediator.Send(new FindCheckingPaperQuery(subjectCode, examinationName), ct) is { } paper ? Ok(paper) : NoContent();

    /// <summary>Uploads a PDF, JPG or PNG question paper as the checking reference of a subject. It is read in the background. Replace: take the place of the current one.</summary>
    [HttpPost("question-paper/{subjectCode}"), HasPermission(Permissions.CheckingUpload), RequestSizeLimit(CheckingRules.MaximumPaperBytes + 65536),
     ProducesResponseType<CheckingPaperDto>(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> UploadPaper(string subjectCode, IFormFile? file, [FromForm] string? examinationName, [FromForm] bool replace, CancellationToken ct)
    {
        if (file is null || file.Length == 0) throw new BusinessRuleException("Choose the question paper file.");
        if (file.Length > CheckingRules.MaximumPaperBytes) throw new BusinessRuleException("The question paper is larger than 20 MB.");
        var result = await mediator.Send(new UploadCheckingPaperCommand(subjectCode, examinationName, replace, new UploadFileInput(file.FileName, await ReadAsync(file, ct))), ct);
        return Accepted(result);
    }

    [HttpGet("question-papers/{id:int}"), HasPermission(Permissions.CheckingView)]
    public Task<CheckingPaperDto> Paper(int id, CancellationToken ct) => mediator.Send(new GetCheckingPaperQuery(id), ct);

    /// <summary>The uploaded question paper file, decrypted for viewing.</summary>
    [HttpGet("question-papers/{id:int}/file"), HasPermission(Permissions.CheckingView)]
    public async Task<IActionResult> PaperFile(int id, CancellationToken ct)
    {
        var file = await mediator.Send(new GetCheckingPaperFileQuery(id), ct);
        Response.Headers.CacheControl = "private, no-store";
        return File(file.Content, file.ContentType);
    }

    /// <summary>Confirms the questions read from the paper, which makes it the locked checking reference of its subject.</summary>
    [HttpPost("question-papers/{id:int}/confirm"), HasPermission(Permissions.CheckingUpload)]
    public Task<CheckingPaperDto> ConfirmPaper(int id, WorkflowPaperRequest r, CancellationToken ct) =>
        mediator.Send(new ConfirmCheckingPaperCommand(id, r.Questions, r.Instructions, r.RowVersion), ct);

    // Step 3: the inside answer pages.

    /// <summary>Adds inside pages (several images, or a PDF) after those already there. No barcodes are needed.</summary>
    [HttpPost("answer-pages/{answerBookId:int}"), HasPermission(Permissions.CheckingUpload), RequestSizeLimit(MaximumPages), RequestFormLimits(MultipartBodyLengthLimit = MaximumPages)]
    public async Task<SubmissionDto> AddPages(int answerBookId, [FromForm] List<IFormFile> files, CancellationToken ct)
    {
        if (files is null || files.Count == 0) throw new BusinessRuleException("Choose the answer pages to upload.");
        var inputs = new List<UploadFileInput>();
        foreach (var file in files)
        {
            if (file.Length > UploadFileInput.MaximumBytes) throw new BusinessRuleException($"{Path.GetFileName(file.FileName)} is too large.");
            inputs.Add(new UploadFileInput(file.FileName, await ReadAsync(file, ct)));
        }
        return await mediator.Send(new AddSubmissionPagesCommand(answerBookId, inputs), ct);
    }

    [HttpGet("submissions"), HasPermission(Permissions.CheckingView)]
    public Task<PagedResult<SubmissionListItemDto>> Submissions([FromQuery] GetSubmissionsQuery query, CancellationToken ct) => mediator.Send(query, ct);

    [HttpGet("submissions/{id:int}"), HasPermission(Permissions.CheckingView)]
    public Task<SubmissionDto> Submission(int id, CancellationToken ct) => mediator.Send(new GetSubmissionQuery(id), ct);

    /// <summary>One inside page as a JPEG, or its thumbnail. Never the front page.</summary>
    [HttpGet("submissions/{id:int}/pages/{pageId:int}/image"), HasPermission(Permissions.CheckingView, Permissions.EvaluationsApprove)]
    public async Task<IActionResult> PageImage(int id, int pageId, [FromQuery] bool thumbnail, CancellationToken ct)
    {
        var image = await mediator.Send(new GetSubmissionPageImageQuery(id, pageId, thumbnail), ct);
        Response.Headers.CacheControl = "private, no-store";
        return File(image.Content, image.ContentType);
    }

    [HttpPut("submissions/{id:int}/pages/order"), HasPermission(Permissions.CheckingUpload)]
    public Task<SubmissionDto> OrderPages(int id, WorkflowPageOrderRequest r, CancellationToken ct) => mediator.Send(new ReorderSubmissionPagesCommand(id, r.PageIds, r.RowVersion), ct);

    [HttpPost("submissions/{id:int}/pages/{pageId:int}/delete"), HasPermission(Permissions.CheckingUpload)]
    public Task<SubmissionDto> DeletePage(int id, int pageId, WorkflowRowVersionRequest r, CancellationToken ct) => mediator.Send(new DeleteSubmissionPageCommand(id, pageId, r.RowVersion), ct);

    /// <summary>"Save &amp; Send to AI Checking": only the inside pages and the questions leave the server.</summary>
    [HttpPost("submissions/{id:int}/send"), HasPermission(Permissions.CheckingUpload)]
    public Task<SubmissionDto> Send(int id, WorkflowRowVersionRequest r, CancellationToken ct) => mediator.Send(new SendSubmissionCommand(id, r.RowVersion), ct);

    [HttpPost("submissions/{id:int}/cancel"), HasPermission(Permissions.CheckingUpload)]
    public async Task<IActionResult> Cancel(int id, WorkflowReasonRequest r, CancellationToken ct)
    {
        await mediator.Send(new CancelSubmissionCommand(id, r.Reason, r.RowVersion), ct);
        return NoContent();
    }

    // Checking and approving the marks: these screens show the SUB number, never the roll number.

    [HttpGet("submissions/{id:int}/marking"), HasPermission(Permissions.CheckingMark, Permissions.EvaluationsApprove)]
    public Task<SubmissionMarkingDto> Marking(int id, CancellationToken ct) => mediator.Send(new GetSubmissionMarkingQuery(id), ct);

    [HttpPut("submissions/{id:int}/marks"), HasPermission(Permissions.CheckingMark)]
    public Task<SubmissionMarkingDto> SaveMarks(int id, WorkflowMarksRequest r, CancellationToken ct) => mediator.Send(new SaveCheckedMarksCommand(id, r.Marks, r.RowVersion), ct);

    [HttpPost("submissions/{id:int}/submit"), HasPermission(Permissions.CheckingMark)]
    public Task<SubmissionMarkingDto> Submit(int id, WorkflowRowVersionRequest r, CancellationToken ct) => mediator.Send(new SubmitCheckedMarksCommand(id, r.RowVersion), ct);

    [HttpGet("approvals"), HasPermission(Permissions.EvaluationsApprove)]
    public Task<PagedResult<ApprovalQueueItemDto>> Approvals([FromQuery] GetCheckingApprovalsQuery query, CancellationToken ct) => mediator.Send(query, ct);

    [HttpPost("submissions/{id:int}/approve"), HasPermission(Permissions.EvaluationsApprove)]
    public Task<SubmissionMarkingDto> Approve(int id, WorkflowRowVersionRequest r, CancellationToken ct) => mediator.Send(new ApproveSubmissionCommand(id, r.RowVersion), ct);

    [HttpPost("submissions/{id:int}/send-back"), HasPermission(Permissions.EvaluationsApprove)]
    public Task<SubmissionMarkingDto> SendBack(int id, WorkflowSendBackRequest r, CancellationToken ct) =>
        mediator.Send(new SendBackSubmissionCommand(id, r.ForReevaluation, r.Reason, r.RowVersion), ct);

    private static async Task<byte[]> ReadAsync(IFormFile file, CancellationToken ct)
    {
        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        return buffer.ToArray();
    }
}
