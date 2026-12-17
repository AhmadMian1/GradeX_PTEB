using GradeX.API.Security;
using GradeX.Application.Common;
using GradeX.Application.Features.Approvals;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GradeX.API.Controllers;

public sealed record SubmitRequest(byte[] RowVersion);
public sealed record RejectRequest(byte[] RowVersion, string Reason);

/// <summary>Maker-checker approval of papers, answer keys and rubrics. Approving itself is on each document's own controller.</summary>
[ApiController, Route("api"), Produces("application/json")]
public sealed class ApprovalsController(ISender mediator) : ControllerBase
{
    /// <summary>Submitted versions waiting for a decision, limited to what the caller may approve.</summary>
    [HttpGet("approvals"), HasPermission(Permissions.PapersApprove, Permissions.AnswerKeysApprove, Permissions.RubricsApprove)]
    public Task<PagedResult<PendingApprovalDto>> Pending([FromQuery] GetPendingApprovalsQuery query, CancellationToken ct) => mediator.Send(query, ct);

    /// <summary>Checks that the version is complete and locks it until it is approved, rejected or withdrawn.</summary>
    [HttpPost("paper-versions/{id:int}/submit"), HasPermission(Permissions.PapersManage)]
    public Task<IActionResult> SubmitPaper(int id, SubmitRequest r, CancellationToken ct) => Run(new SubmitDocumentCommand(DocumentKind.Paper, id, r.RowVersion), ct);
    [HttpPost("answer-keys/{id:int}/submit"), HasPermission(Permissions.AnswerKeysManage)]
    public Task<IActionResult> SubmitKey(int id, SubmitRequest r, CancellationToken ct) => Run(new SubmitDocumentCommand(DocumentKind.AnswerKey, id, r.RowVersion), ct);
    [HttpPost("rubrics/{id:int}/submit"), HasPermission(Permissions.RubricsManage)]
    public Task<IActionResult> SubmitRubric(int id, SubmitRequest r, CancellationToken ct) => Run(new SubmitDocumentCommand(DocumentKind.Rubric, id, r.RowVersion), ct);

    /// <summary>Returns a submitted version to draft for more changes.</summary>
    [HttpPost("paper-versions/{id:int}/withdraw"), HasPermission(Permissions.PapersManage)]
    public Task<IActionResult> WithdrawPaper(int id, SubmitRequest r, CancellationToken ct) => Run(new WithdrawDocumentCommand(DocumentKind.Paper, id, r.RowVersion), ct);
    [HttpPost("answer-keys/{id:int}/withdraw"), HasPermission(Permissions.AnswerKeysManage)]
    public Task<IActionResult> WithdrawKey(int id, SubmitRequest r, CancellationToken ct) => Run(new WithdrawDocumentCommand(DocumentKind.AnswerKey, id, r.RowVersion), ct);
    [HttpPost("rubrics/{id:int}/withdraw"), HasPermission(Permissions.RubricsManage)]
    public Task<IActionResult> WithdrawRubric(int id, SubmitRequest r, CancellationToken ct) => Run(new WithdrawDocumentCommand(DocumentKind.Rubric, id, r.RowVersion), ct);

    /// <summary>Returns a submitted version to its makers with a reason. Refused for anyone who worked on it.</summary>
    [HttpPost("paper-versions/{id:int}/reject"), HasPermission(Permissions.PapersApprove)]
    public Task<IActionResult> RejectPaper(int id, RejectRequest r, CancellationToken ct) => Run(new RejectDocumentCommand(DocumentKind.Paper, id, r.RowVersion, r.Reason), ct);
    [HttpPost("answer-keys/{id:int}/reject"), HasPermission(Permissions.AnswerKeysApprove)]
    public Task<IActionResult> RejectKey(int id, RejectRequest r, CancellationToken ct) => Run(new RejectDocumentCommand(DocumentKind.AnswerKey, id, r.RowVersion, r.Reason), ct);
    [HttpPost("rubrics/{id:int}/reject"), HasPermission(Permissions.RubricsApprove)]
    public Task<IActionResult> RejectRubric(int id, RejectRequest r, CancellationToken ct) => Run(new RejectDocumentCommand(DocumentKind.Rubric, id, r.RowVersion, r.Reason), ct);

    /// <summary>Who created, edited, submitted, rejected and approved the version, newest first.</summary>
    [HttpGet("paper-versions/{id:int}/history"), HasPermission(Permissions.PapersView)]
    public Task<DocumentHistoryDto> PaperHistory(int id, CancellationToken ct) => mediator.Send(new GetDocumentHistoryQuery(DocumentKind.Paper, id), ct);
    [HttpGet("answer-keys/{id:int}/history"), HasPermission(Permissions.AnswerKeysView)]
    public Task<DocumentHistoryDto> KeyHistory(int id, CancellationToken ct) => mediator.Send(new GetDocumentHistoryQuery(DocumentKind.AnswerKey, id), ct);
    [HttpGet("rubrics/{id:int}/history"), HasPermission(Permissions.RubricsView)]
    public Task<DocumentHistoryDto> RubricHistory(int id, CancellationToken ct) => mediator.Send(new GetDocumentHistoryQuery(DocumentKind.Rubric, id), ct);

    private async Task<IActionResult> Run(IRequest command, CancellationToken ct)
    {
        await mediator.Send(command, ct);
        return NoContent();
    }
}
