using System.Text;
using GradeX.API.Security;
using GradeX.Application.Common;
using GradeX.Application.Features.Academics;
using GradeX.Application.Features.Candidates;
using GradeX.Application.Features.Examinations;
using GradeX.Domain.Academics;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GradeX.API.Controllers;

public sealed record IdResponse(int Id);

/// <summary>Sessions, technologies and subjects.</summary>
[ApiController, Route("api"), Produces("application/json")]
public sealed class AcademicsController(ISender mediator) : ControllerBase
{
    /// <summary>Active sessions, technologies and subjects for pickers.</summary>
    [HttpGet("academics/options"), HasPermission(Permissions.AcademicsView, Permissions.ExaminationsView, Permissions.CandidatesView, Permissions.PapersView)]
    public Task<AcademicOptionsDto> Options(CancellationToken ct) => mediator.Send(new GetAcademicOptionsQuery(), ct);

    [HttpGet("sessions"), HasPermission(Permissions.AcademicsView)]
    public Task<PagedResult<AcademicSessionDto>> Sessions([FromQuery] GetSessionsQuery query, CancellationToken ct) => mediator.Send(query, ct);
    [HttpPost("sessions"), HasPermission(Permissions.AcademicsManage)]
    public async Task<IdResponse> CreateSession(SaveSessionCommand c, CancellationToken ct) => new(await mediator.Send(c with { Id = null }, ct));
    [HttpPut("sessions/{id:int}"), HasPermission(Permissions.AcademicsManage)]
    public async Task<IdResponse> UpdateSession(int id, SaveSessionCommand c, CancellationToken ct) => new(await mediator.Send(c with { Id = id }, ct));

    [HttpGet("technologies"), HasPermission(Permissions.AcademicsView)]
    public Task<PagedResult<TechnologyDto>> Technologies([FromQuery] GetTechnologiesQuery query, CancellationToken ct) => mediator.Send(query, ct);
    [HttpPost("technologies"), HasPermission(Permissions.AcademicsManage)]
    public async Task<IdResponse> CreateTechnology(SaveTechnologyCommand c, CancellationToken ct) => new(await mediator.Send(c with { Id = null }, ct));
    [HttpPut("technologies/{id:int}"), HasPermission(Permissions.AcademicsManage)]
    public async Task<IdResponse> UpdateTechnology(int id, SaveTechnologyCommand c, CancellationToken ct) => new(await mediator.Send(c with { Id = id }, ct));

    [HttpGet("subjects"), HasPermission(Permissions.AcademicsView)]
    public Task<PagedResult<SubjectDto>> Subjects([FromQuery] GetSubjectsQuery query, CancellationToken ct) => mediator.Send(query, ct);
    [HttpPost("subjects"), HasPermission(Permissions.AcademicsManage)]
    public async Task<IdResponse> CreateSubject(SaveSubjectCommand c, CancellationToken ct) => new(await mediator.Send(c with { Id = null }, ct));
    [HttpPut("subjects/{id:int}"), HasPermission(Permissions.AcademicsManage)]
    public async Task<IdResponse> UpdateSubject(int id, SaveSubjectCommand c, CancellationToken ct) => new(await mediator.Send(c with { Id = id }, ct));
}

[ApiController, Route("api/examinations"), Produces("application/json")]
public sealed class ExaminationsController(ISender mediator) : ControllerBase
{
    private const int MaximumUploadBytes = 5 * 1024 * 1024;

    public sealed record SubjectsRequest(IReadOnlyList<int> SubjectIds);
    public sealed record ExaminationStatusRequest(ExaminationStatus Status);
    public sealed record RegistrationRequest(bool IsOpen);
    public sealed record RollRegistrationRequest(IReadOnlyList<int>? ExaminationSubjectIds);

    [HttpGet, HasPermission(Permissions.ExaminationsView)]
    public Task<PagedResult<ExaminationListItemDto>> List([FromQuery] GetExaminationsQuery query, CancellationToken ct) => mediator.Send(query, ct);

    /// <summary>Examinations for pickers, newest first.</summary>
    [HttpGet("options"), HasPermission(Permissions.ExaminationsView, Permissions.CandidatesView, Permissions.PapersView, Permissions.ScanningView, Permissions.EvaluationsView)]
    public Task<IReadOnlyList<ExaminationOptionDto>> Options(CancellationToken ct) => mediator.Send(new GetExaminationOptionsQuery(), ct);

    /// <summary>Figures for the examination dashboard.</summary>
    [HttpGet("overview"), HasPermission(Permissions.ExaminationsView)]
    public Task<ExaminationOverviewDto> Overview(CancellationToken ct) => mediator.Send(new GetExaminationOverviewQuery(), ct);

    /// <summary>The nine activation conditions and what still stops each one.</summary>
    [HttpGet("{id:int}/readiness"), HasPermission(Permissions.ExaminationsView)]
    public Task<ReadinessDto> Readiness(int id, CancellationToken ct) => mediator.Send(new GetReadinessQuery(id), ct);

    [HttpGet("{id:int}"), HasPermission(Permissions.ExaminationsView, Permissions.CandidatesView, Permissions.PapersView)]
    public Task<ExaminationDetailDto> Get(int id, CancellationToken ct) => mediator.Send(new GetExaminationQuery(id), ct);

    [HttpPost, HasPermission(Permissions.ExaminationsManage)]
    public async Task<IdResponse> Create(SaveExaminationCommand c, CancellationToken ct) => new(await mediator.Send(c with { Id = null }, ct));

    [HttpPut("{id:int}"), HasPermission(Permissions.ExaminationsManage)]
    public async Task<IdResponse> Update(int id, SaveExaminationCommand c, CancellationToken ct) => new(await mediator.Send(c with { Id = id }, ct));

    /// <summary>Replaces the subjects examined for one technology. An empty list removes the technology.</summary>
    [HttpPut("{id:int}/technologies/{technologyId:int}"), HasPermission(Permissions.ExaminationsManage)]
    public async Task<IActionResult> SetSubjects(int id, int technologyId, SubjectsRequest r, CancellationToken ct)
    {
        await mediator.Send(new SetExaminationSubjectsCommand(id, technologyId, r.SubjectIds), ct);
        return NoContent();
    }

    /// <summary>Draft, scheduled, inProgress (shown as Active), completed or cancelled. Activating requires every readiness condition.</summary>
    [HttpPut("{id:int}/status"), HasPermission(Permissions.ExaminationsManage)]
    public async Task<IActionResult> SetStatus(int id, ExaminationStatusRequest r, CancellationToken ct)
    {
        await mediator.Send(new SetExaminationStatusCommand(id, r.Status), ct);
        return NoContent();
    }

    /// <summary>Opens or closes candidate registration.</summary>
    [HttpPut("{id:int}/registration"), HasPermission(Permissions.ExaminationsManage)]
    public async Task<IActionResult> SetRegistration(int id, RegistrationRequest r, CancellationToken ct)
    {
        await mediator.Send(new SetRegistrationOpenCommand(id, r.IsOpen), ct);
        return NoContent();
    }

    /// <summary>The date sheet. Contains no question content.</summary>
    [HttpGet("{id:int}/schedule"), HasPermission(Permissions.ExaminationsView)]
    public Task<IReadOnlyList<ScheduleItemDto>> Schedule(int id, CancellationToken ct) => mediator.Send(new GetScheduleQuery(id), ct);

    /// <summary>The official roll number list that registrations are checked against.</summary>
    [HttpGet("{id:int}/official-roll-numbers"), HasPermission(Permissions.CandidatesView)]
    public Task<PagedResult<OfficialRollNumberDto>> OfficialList(int id, string? search = null, bool? isRegistered = null, int page = 1, int pageSize = 10, CancellationToken ct = default) =>
        mediator.Send(new GetOfficialRollNumbersQuery(id, search, isRegistered, page, pageSize), ct);

    /// <summary>
    /// Imports a CSV or Excel file with RollNumber, RegistrationNumber, CandidateName, TechnologyCode and optionally FatherName, Centre and SubjectCodes.
    /// Saves nothing if any row is wrong, unless validOnly is true.
    /// </summary>
    [HttpPost("{id:int}/official-roll-numbers"), HasPermission(Permissions.CandidatesManage), RequestSizeLimit(MaximumUploadBytes + 65536)]
    public async Task<ImportResultDto> ImportOfficialList(int id, IFormFile file, [FromForm] bool validOnly = false, CancellationToken ct = default)
    {
        if (file is null || file.Length == 0) throw new BusinessRuleException("The file is empty.");
        if (file.Length > MaximumUploadBytes) throw new BusinessRuleException("The file is larger than 5 MB. Split it into parts.");
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        return await mediator.Send(new ImportOfficialRollNumbersCommand(id, buffer.ToArray(), validOnly), ct);
    }

    /// <summary>What the official list says about a roll number: candidate, centre, subjects and their papers, and anything that stops registration.</summary>
    [HttpGet("{id:int}/roll-numbers/{rollNumber}"), HasPermission(Permissions.CandidatesView)]
    public Task<RollNumberLookupDto> LookUpRollNumber(int id, string rollNumber, CancellationToken ct) => mediator.Send(new LookUpRollNumberQuery(id, rollNumber), ct);

    /// <summary>Registers by roll number, creating the candidate from the official list when needed.</summary>
    [HttpPost("{id:int}/roll-numbers/{rollNumber}/register"), HasPermission(Permissions.CandidatesManage)]
    public async Task<IdResponse> RegisterRollNumber(int id, string rollNumber, RollRegistrationRequest r, CancellationToken ct) =>
        new(await mediator.Send(new RegisterRollNumberCommand(id, rollNumber, r.ExaminationSubjectIds), ct));

    /// <summary>Registers everyone on the official list who is not registered yet, for the subjects they are entered for. addMissingSubjects also updates registered candidates.</summary>
    [HttpPost("{id:int}/register-official"), HasPermission(Permissions.CandidatesManage)]
    public Task<BulkRegistrationResultDto> RegisterOfficial(int id, bool addMissingSubjects = false, CancellationToken ct = default) =>
        mediator.Send(new RegisterFromOfficialListCommand(id, addMissingSubjects), ct);
}

[ApiController, Route("api"), Produces("application/json")]
public sealed class CandidatesController(ISender mediator) : ControllerBase
{
    public sealed record RegistrationSubjectsRequest(IReadOnlyList<int> ExaminationSubjectIds, byte[] RowVersion);

    [HttpGet("candidates"), HasPermission(Permissions.CandidatesView)]
    public Task<PagedResult<CandidateListItemDto>> List([FromQuery] GetCandidatesQuery query, CancellationToken ct) => mediator.Send(query, ct);

    /// <summary>The candidate with registrations, subjects and the examiner of each paper.</summary>
    [HttpGet("candidates/{id:int}"), HasPermission(Permissions.CandidatesView)]
    public Task<CandidateDetailDto> Get(int id, CancellationToken ct) => mediator.Send(new GetCandidateQuery(id), ct);

    [HttpPost("candidates"), HasPermission(Permissions.CandidatesManage)]
    public async Task<IdResponse> Create(SaveCandidateCommand c, CancellationToken ct) => new(await mediator.Send(c with { Id = null }, ct));

    [HttpPut("candidates/{id:int}"), HasPermission(Permissions.CandidatesManage)]
    public async Task<IdResponse> Update(int id, SaveCandidateCommand c, CancellationToken ct) => new(await mediator.Send(c with { Id = id }, ct));

    [HttpGet("registrations"), HasPermission(Permissions.CandidatesView)]
    public Task<PagedResult<RegistrationListItemDto>> Registrations([FromQuery] GetRegistrationsQuery query, CancellationToken ct) => mediator.Send(query, ct);

    /// <summary>Looks a roll number up in an examination. Scanning uses this to verify answer books.</summary>
    [HttpGet("registrations/lookup"), HasPermission(Permissions.CandidatesView)]
    public Task<RegistrationDetailDto> Lookup(int examinationId, string rollNumber, CancellationToken ct) => mediator.Send(new FindRegistrationQuery(examinationId, rollNumber), ct);

    /// <summary>Registers a candidate. The roll number must match the official list. No subjects means all of the technology's subjects.</summary>
    [HttpPost("registrations"), HasPermission(Permissions.CandidatesManage)]
    public async Task<IdResponse> Register(RegisterCandidateCommand c, CancellationToken ct) => new(await mediator.Send(c, ct));

    [HttpPut("registrations/{id:int}/subjects"), HasPermission(Permissions.CandidatesManage)]
    public async Task<IActionResult> SetSubjects(int id, RegistrationSubjectsRequest r, CancellationToken ct)
    {
        await mediator.Send(new SetRegistrationSubjectsCommand(id, r.ExaminationSubjectIds, r.RowVersion), ct);
        return NoContent();
    }

    [HttpPost("registrations/{id:int}/cancel"), HasPermission(Permissions.CandidatesManage)]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        await mediator.Send(new CancelRegistrationCommand(id), ct);
        return NoContent();
    }

    [HttpDelete("official-roll-numbers/{id:int}"), HasPermission(Permissions.CandidatesManage)]
    public async Task<IActionResult> RemoveOfficial(int id, CancellationToken ct)
    {
        await mediator.Send(new RemoveOfficialRollNumberCommand(id), ct);
        return NoContent();
    }
}
