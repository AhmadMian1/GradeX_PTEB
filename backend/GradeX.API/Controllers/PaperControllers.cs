using GradeX.API.Security;
using GradeX.Application.Common;
using GradeX.Application.Features.Assignments;
using GradeX.Application.Features.Marking;
using GradeX.Application.Features.Papers;
using GradeX.Domain.Academics;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GradeX.API.Controllers;

/// <summary>The comment is optional and kept in the approval history.</summary>
public sealed record ApproveRequest(byte[] RowVersion, string? Comment = null);
public sealed record RowVersionBody(byte[] RowVersion);
public sealed record RubricInstructionsRequest(string? Instructions, byte[] RowVersion);
public sealed record ExtractedCountResponse(int Questions);

[ApiController, Route("api"), Produces("application/json")]
public sealed class PapersController(ISender mediator) : ControllerBase
{
    [HttpGet("papers"), HasPermission(Permissions.PapersView)]
    public Task<PagedResult<PaperListItemDto>> List([FromQuery] GetPapersQuery query, CancellationToken ct) => mediator.Send(query, ct);

    [HttpGet("papers/{id:int}"), HasPermission(Permissions.PapersView)]
    public Task<PaperDetailDto> Get(int id, CancellationToken ct) => mediator.Send(new GetPaperQuery(id), ct);

    /// <summary>Creates a paper with version 1 as a draft.</summary>
    [HttpPost("papers"), HasPermission(Permissions.PapersManage)]
    public async Task<IdResponse> Create(CreatePaperCommand c, CancellationToken ct) => new(await mediator.Send(c, ct));

    [HttpPut("papers/{id:int}"), HasPermission(Permissions.PapersManage)]
    public async Task<IActionResult> Update(int id, UpdatePaperCommand c, CancellationToken ct)
    {
        await mediator.Send(c with { Id = id }, ct);
        return NoContent();
    }

    /// <summary>Sets date, time and duration. Rejects overlaps for candidates of the same technology.</summary>
    [HttpPut("papers/{id:int}/schedule"), HasPermission(Permissions.ExaminationsManage)]
    public async Task<IActionResult> Schedule(int id, SchedulePaperCommand c, CancellationToken ct)
    {
        await mediator.Send(c with { Id = id }, ct);
        return NoContent();
    }

    /// <summary>Starts a new draft version from the latest one.</summary>
    [HttpPost("papers/{id:int}/versions"), HasPermission(Permissions.PapersManage)]
    public async Task<IdResponse> CreateVersion(int id, CancellationToken ct) => new(await mediator.Send(new CreatePaperVersionCommand(id), ct));

    /// <summary>The version with its parts, questions and anything still wrong with the marks.</summary>
    [HttpGet("paper-versions/{id:int}"), HasPermission(Permissions.PapersView)]
    public Task<PaperVersionDto> GetVersion(int id, CancellationToken ct) => mediator.Send(new GetPaperVersionQuery(id), ct);

    [HttpPut("paper-versions/{id:int}"), HasPermission(Permissions.PapersManage)]
    public async Task<IActionResult> UpdateVersion(int id, UpdatePaperVersionCommand c, CancellationToken ct)
    {
        await mediator.Send(c with { Id = id }, ct);
        return NoContent();
    }

    /// <summary>Locks the version and replaces the previously approved one.</summary>
    [HttpPost("paper-versions/{id:int}/approve"), HasPermission(Permissions.PapersApprove)]
    public async Task<IActionResult> Approve(int id, ApproveRequest r, CancellationToken ct)
    {
        await mediator.Send(new ApprovePaperVersionCommand(id, r.RowVersion, r.Comment), ct);
        return NoContent();
    }

    /// <summary>Replaces the parts and questions of a draft with those read from its original. Each one must then be reviewed.</summary>
    [HttpPost("paper-versions/{id:int}/extract-questions"), HasPermission(Permissions.PapersManage)]
    public async Task<ExtractedCountResponse> ExtractQuestions(int id, RowVersionBody r, CancellationToken ct) =>
        new(await mediator.Send(new ExtractQuestionsCommand(id, r.RowVersion), ct));

    /// <summary>Confirms that the parts and questions match the original. Required before submitting.</summary>
    [HttpPost("paper-versions/{id:int}/confirm-structure"), HasPermission(Permissions.PapersManage)]
    public async Task<IActionResult> ConfirmStructure(int id, RowVersionBody r, CancellationToken ct)
    {
        await mediator.Send(new ConfirmStructureCommand(id, r.RowVersion), ct);
        return NoContent();
    }

    /// <summary>Records that a flagged question was compared with the original.</summary>
    [HttpPost("questions/{id:int}/verify"), HasPermission(Permissions.PapersManage)]
    public async Task<IActionResult> VerifyQuestion(int id, RowVersionBody r, CancellationToken ct)
    {
        await mediator.Send(new VerifyQuestionCommand(id, r.RowVersion), ct);
        return NoContent();
    }

    [HttpPost("paper-versions/{id:int}/parts"), HasPermission(Permissions.PapersManage)]
    public async Task<IdResponse> AddPart(int id, SavePartCommand c, CancellationToken ct) => new(await mediator.Send(c with { Id = null, PaperVersionId = id }, ct));

    [HttpPut("paper-parts/{id:int}"), HasPermission(Permissions.PapersManage)]
    public async Task<IdResponse> UpdatePart(int id, SavePartCommand c, CancellationToken ct) => new(await mediator.Send(c with { Id = id }, ct));

    [HttpDelete("paper-parts/{id:int}"), HasPermission(Permissions.PapersManage)]
    public async Task<IActionResult> DeletePart(int id, CancellationToken ct)
    {
        await mediator.Send(new DeletePartCommand(id), ct);
        return NoContent();
    }

    /// <summary>Adds a question, or a subquestion when parentId is given. Use count to add several at once.</summary>
    [HttpPost("paper-parts/{id:int}/questions"), HasPermission(Permissions.PapersManage)]
    public async Task<IdResponse> AddQuestion(int id, SaveQuestionCommand c, CancellationToken ct) => new(await mediator.Send(c with { Id = null, PartId = id }, ct));

    [HttpPut("questions/{id:int}"), HasPermission(Permissions.PapersManage)]
    public async Task<IdResponse> UpdateQuestion(int id, SaveQuestionCommand c, CancellationToken ct) => new(await mediator.Send(c with { Id = id, Count = 1 }, ct));

    [HttpDelete("questions/{id:int}"), HasPermission(Permissions.PapersManage)]
    public async Task<IActionResult> DeleteQuestion(int id, CancellationToken ct)
    {
        await mediator.Send(new DeleteQuestionCommand(id), ct);
        return NoContent();
    }
}

[ApiController, Route("api"), Produces("application/json")]
public sealed class MarkingController(ISender mediator) : ControllerBase
{
    [HttpGet("paper-versions/{id:int}/answer-keys"), HasPermission(Permissions.AnswerKeysView)]
    public Task<IReadOnlyList<VersionSummaryDto>> AnswerKeys(int id, CancellationToken ct) => mediator.Send(new GetAnswerKeyVersionsQuery(id), ct);

    [HttpPost("paper-versions/{id:int}/answer-keys"), HasPermission(Permissions.AnswerKeysManage)]
    public async Task<IdResponse> CreateAnswerKey(int id, CancellationToken ct) => new(await mediator.Send(new CreateAnswerKeyCommand(id), ct));

    [HttpGet("answer-keys/{id:int}"), HasPermission(Permissions.AnswerKeysView)]
    public Task<AnswerKeyDto> AnswerKey(int id, CancellationToken ct) => mediator.Send(new GetAnswerKeyQuery(id), ct);

    [HttpPut("answer-keys/{id:int}/questions/{questionId:int}"), HasPermission(Permissions.AnswerKeysManage)]
    public async Task<IActionResult> SaveAnswer(int id, int questionId, SaveAnswerCommand c, CancellationToken ct)
    {
        await mediator.Send(c with { AnswerKeyId = id, QuestionId = questionId }, ct);
        return NoContent();
    }

    [HttpPost("answer-keys/{id:int}/approve"), HasPermission(Permissions.AnswerKeysApprove)]
    public async Task<IActionResult> ApproveAnswerKey(int id, ApproveRequest r, CancellationToken ct)
    {
        await mediator.Send(new ApproveAnswerKeyCommand(id, r.RowVersion, r.Comment), ct);
        return NoContent();
    }

    [HttpGet("paper-versions/{id:int}/rubrics"), HasPermission(Permissions.RubricsView)]
    public Task<IReadOnlyList<VersionSummaryDto>> Rubrics(int id, CancellationToken ct) => mediator.Send(new GetRubricVersionsQuery(id), ct);

    [HttpPost("paper-versions/{id:int}/rubrics"), HasPermission(Permissions.RubricsManage)]
    public async Task<IdResponse> CreateRubric(int id, CancellationToken ct) => new(await mediator.Send(new CreateRubricCommand(id), ct));

    [HttpGet("rubrics/{id:int}"), HasPermission(Permissions.RubricsView)]
    public Task<RubricDto> Rubric(int id, CancellationToken ct) => mediator.Send(new GetRubricQuery(id), ct);

    [HttpPut("rubrics/{id:int}/questions/{questionId:int}"), HasPermission(Permissions.RubricsManage)]
    public async Task<IActionResult> SaveRule(int id, int questionId, SaveRubricRuleCommand c, CancellationToken ct)
    {
        await mediator.Send(c with { RubricId = id, QuestionId = questionId }, ct);
        return NoContent();
    }

    [HttpPost("rubrics/{id:int}/approve"), HasPermission(Permissions.RubricsApprove)]
    public async Task<IActionResult> ApproveRubric(int id, ApproveRequest r, CancellationToken ct)
    {
        await mediator.Send(new ApproveRubricCommand(id, r.RowVersion, r.Comment), ct);
        return NoContent();
    }

    /// <summary>Subject-specific marking instructions for the whole paper.</summary>
    [HttpPut("rubrics/{id:int}/instructions"), HasPermission(Permissions.RubricsManage)]
    public async Task<IActionResult> SaveInstructions(int id, RubricInstructionsRequest r, CancellationToken ct)
    {
        await mediator.Send(new SaveRubricInstructionsCommand(id, r.Instructions, r.RowVersion), ct);
        return NoContent();
    }

    /// <summary>The approved paper, answer key and rubric together. Fails with 422 until all three are approved.</summary>
    [HttpGet("papers/{id:int}/evaluation-package"), HasPermission(Permissions.RubricsView), HasPermission(Permissions.AnswerKeysView)]
    public Task<EvaluationPackageDto> Package(int id, CancellationToken ct) => mediator.Send(new GetEvaluationPackageQuery(id), ct);
}

[ApiController, Route("api/assignments"), Produces("application/json")]
public sealed class AssignmentsController(ISender mediator) : ControllerBase
{
    public sealed record AssignmentStatusRequest(AssignmentStatus Status);
    public sealed record AllocateRequest(string? FromRollNumber, string? ToRollNumber);
    public sealed record CountResponse(int Count);

    [HttpGet, HasPermission(Permissions.AssignmentsView)]
    public Task<PagedResult<AssignmentDto>> List([FromQuery] GetAssignmentsQuery query, CancellationToken ct) => mediator.Send(query, ct);

    /// <summary>The signed-in examiner's own assignments.</summary>
    [HttpGet("mine"), HasPermission(Permissions.AssignmentsViewOwn)]
    public Task<PagedResult<AssignmentDto>> Mine([FromQuery] GetMyAssignmentsQuery query, CancellationToken ct) => mediator.Send(query, ct);

    /// <summary>Active examiners with their current load.</summary>
    [HttpGet("examiners"), HasPermission(Permissions.AssignmentsView)]
    public Task<IReadOnlyList<ExaminerOptionDto>> Examiners(CancellationToken ct) => mediator.Send(new GetExaminerOptionsQuery(), ct);

    /// <summary>Papers of an examination that are ready for examiners.</summary>
    [HttpGet("papers"), HasPermission(Permissions.AssignmentsManage)]
    public Task<IReadOnlyList<AssignablePaperDto>> Papers(int examinationId, CancellationToken ct) => mediator.Send(new GetAssignablePapersQuery(examinationId), ct);

    [HttpGet("{id:int}"), HasPermission(Permissions.AssignmentsView)]
    public Task<AssignmentDetailDto> Get(int id, CancellationToken ct) => mediator.Send(new GetAssignmentQuery(id), ct);

    [HttpPost, HasPermission(Permissions.AssignmentsManage)]
    public async Task<IdResponse> Create(CreateAssignmentCommand c, CancellationToken ct) => new(await mediator.Send(c, ct));

    [HttpPut("{id:int}"), HasPermission(Permissions.AssignmentsManage)]
    public async Task<IActionResult> Update(int id, UpdateAssignmentCommand c, CancellationToken ct)
    {
        await mediator.Send(c with { Id = id }, ct);
        return NoContent();
    }

    /// <summary>Cancelling releases the allocated books.</summary>
    [HttpPut("{id:int}/status"), HasPermission(Permissions.AssignmentsManage)]
    public async Task<IActionResult> SetStatus(int id, AssignmentStatusRequest r, CancellationToken ct)
    {
        await mediator.Send(new SetAssignmentStatusCommand(id, r.Status), ct);
        return NoContent();
    }

    [HttpGet("{id:int}/books"), HasPermission(Permissions.AssignmentsView)]
    public Task<PagedResult<AllocatedBookDto>> Books(int id, string? search = null, int page = 1, int pageSize = 10, CancellationToken ct = default) =>
        mediator.Send(new GetAllocatedBooksQuery(id, search, page, pageSize), ct);

    /// <summary>Allocates the next unallocated answer books, optionally within a roll number range, up to the workload.</summary>
    [HttpPost("{id:int}/books"), HasPermission(Permissions.AssignmentsManage)]
    public async Task<CountResponse> Allocate(int id, AllocateRequest r, CancellationToken ct) =>
        new(await mediator.Send(new AllocateBooksCommand(id, r.FromRollNumber, r.ToRollNumber), ct));

    [HttpDelete("{id:int}/books"), HasPermission(Permissions.AssignmentsManage)]
    public async Task<CountResponse> Release(int id, CancellationToken ct) => new(await mediator.Send(new ReleaseBooksCommand(id), ct));
}
