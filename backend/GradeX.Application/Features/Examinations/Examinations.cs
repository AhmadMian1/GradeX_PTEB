using GradeX.Application.Features.Users;
using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Security;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Examinations;

public sealed record ExaminationListItemDto(int Id, string Code, string Name, string Session, DateOnly StartDate, DateOnly EndDate,
    ExaminationStatus Status, bool IsRegistrationOpen, int SubjectCount, int CandidateCount, string? Programme);
/// <summary>Figures for the examination dashboard.</summary>
public sealed record ExaminationOverviewDto(int Draft, int Scheduled, int Active, int Completed, int PapersToReview, int PapersReading, int AwaitingApproval, int RegisteredCandidates);
public sealed record ExaminationSubjectDto(int Id, int SubjectId, string Code, string Name, decimal MaximumMarks, decimal PassingMarks, int CandidateCount);
public sealed record ExaminationTechnologyDto(int TechnologyId, string Name, IReadOnlyList<ExaminationSubjectDto> Subjects);
public sealed record ExaminationDetailDto(int Id, string Code, string Name, int AcademicSessionId, string Session, DateOnly StartDate, DateOnly EndDate,
    string? Programme, string? Board, IReadOnlyList<string> Centres, ExaminationStatus Status, bool IsRegistrationOpen, IReadOnlyList<ExaminationStatus> NextStatuses, bool CanPlan, int CandidateCount,
    IReadOnlyList<ExaminationTechnologyDto> Technologies, byte[] RowVersion);
/// <summary>A line of the date sheet. It carries no question content.</summary>
public sealed record ScheduleItemDto(int PaperId, string SubjectCode, string SubjectName, string PaperType, string Title,
    DateOnly? ExamDate, TimeOnly? StartTime, int DurationMinutes, bool IsApproved, byte[] RowVersion);
public sealed record ExaminationOptionDto(int Id, string Code, string Name, ExaminationStatus Status, bool IsRegistrationOpen);

public sealed record GetExaminationsQuery(string? Search = null, int? SessionId = null, ExaminationStatus? Status = null,
    string SortBy = "startDate", bool Descending = false, int Page = 1, int PageSize = 10)
    : IRequest<PagedResult<ExaminationListItemDto>>, IPagedQuery;
public sealed record GetExaminationOptionsQuery : IRequest<IReadOnlyList<ExaminationOptionDto>>;
public sealed record GetExaminationOverviewQuery : IRequest<ExaminationOverviewDto>;
public sealed record GetExaminationQuery(int Id) : IRequest<ExaminationDetailDto>;
public sealed record GetScheduleQuery(int ExaminationId) : IRequest<IReadOnlyList<ScheduleItemDto>>;

/// <summary>Centres empty means all centres.</summary>
public sealed record SaveExaminationCommand(int? Id, string Code, string Name, int AcademicSessionId, DateOnly StartDate, DateOnly EndDate,
    byte[]? RowVersion = null, string? Programme = null, string? Board = null, IReadOnlyList<string>? Centres = null) : IRequest<int>;
/// <summary>Replaces the subjects examined for one technology. An empty list removes the technology.</summary>
public sealed record SetExaminationSubjectsCommand(int ExaminationId, int TechnologyId, IReadOnlyList<int> SubjectIds) : IRequest;
public sealed record SetExaminationStatusCommand(int Id, ExaminationStatus Status) : IRequest;
public sealed record SetRegistrationOpenCommand(int Id, bool IsOpen) : IRequest;

internal sealed class GetExaminationsValidator : AbstractValidator<GetExaminationsQuery>
{
    private static readonly string[] SortFields = ["code", "name", "startDate"];
    public GetExaminationsValidator()
    {
        this.AddPagingRules();
        RuleFor(q => q.Search).MaximumLength(100);
        RuleFor(q => q.Status).IsInEnum();
        RuleFor(q => q.SortBy).Must(s => SortFields.Contains(s)).WithMessage($"Sort by one of: {string.Join(", ", SortFields)}.");
    }
}
internal sealed class SaveExaminationValidator : AbstractValidator<SaveExaminationCommand>
{
    public SaveExaminationValidator()
    {
        RuleFor(c => c.Code).Code(30);
        RuleFor(c => c.Name).NotEmpty().MaximumLength(200);
        RuleFor(c => c.StartDate).NotEmpty();
        RuleFor(c => c.EndDate).GreaterThanOrEqualTo(c => c.StartDate).WithMessage("The end date cannot be before the start date.");
        RuleFor(c => c.Programme).MaximumLength(150);
        RuleFor(c => c.Board).MaximumLength(150);
        RuleFor(c => c.Centres).Must(c => c is null || c.Count <= 200 && c.All(x => x?.Length <= 150)).WithMessage("List up to 200 centres of at most 150 characters.");
    }
}
internal sealed class SetExaminationSubjectsValidator : AbstractValidator<SetExaminationSubjectsCommand>
{
    public SetExaminationSubjectsValidator() => RuleFor(c => c.SubjectIds).NotNull();
}
internal sealed class SetExaminationStatusValidator : AbstractValidator<SetExaminationStatusCommand>
{
    public SetExaminationStatusValidator() => RuleFor(c => c.Status).IsInEnum();
}

internal sealed class ExaminationQueries(IApplicationDbContext db) :
    IRequestHandler<GetExaminationsQuery, PagedResult<ExaminationListItemDto>>,
    IRequestHandler<GetExaminationOptionsQuery, IReadOnlyList<ExaminationOptionDto>>,
    IRequestHandler<GetExaminationQuery, ExaminationDetailDto>,
    IRequestHandler<GetScheduleQuery, IReadOnlyList<ScheduleItemDto>>, IRequestHandler<GetExaminationOverviewQuery, ExaminationOverviewDto>
{
    public async Task<ExaminationOverviewDto> Handle(GetExaminationOverviewQuery request, CancellationToken ct)
    {
        var statuses = (await db.Examinations.GroupBy(e => e.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct)).ToDictionary(x => x.Key, x => x.Count);
        return new ExaminationOverviewDto(statuses.GetValueOrDefault(ExaminationStatus.Draft), statuses.GetValueOrDefault(ExaminationStatus.Scheduled),
            statuses.GetValueOrDefault(ExaminationStatus.InProgress), statuses.GetValueOrDefault(ExaminationStatus.Completed),
            await db.PaperUploads.CountAsync(u => u.Status == PaperUploadStatus.NeedsReview || u.Status == PaperUploadStatus.Failed, ct),
            await db.PaperUploads.CountAsync(u => u.Status == PaperUploadStatus.Queued || u.Status == PaperUploadStatus.Processing, ct),
            await db.PaperVersions.CountAsync(v => v.Status == DocumentStatus.Submitted, ct) + await db.AnswerKeys.CountAsync(k => k.Status == DocumentStatus.Submitted, ct)
                + await db.MarkingRubrics.CountAsync(r => r.Status == DocumentStatus.Submitted, ct),
            await db.ExamRegistrations.CountAsync(r => r.Status == RegistrationStatus.Registered && (r.Examination.Status == ExaminationStatus.Scheduled || r.Examination.Status == ExaminationStatus.InProgress), ct));
    }

    public Task<PagedResult<ExaminationListItemDto>> Handle(GetExaminationsQuery q, CancellationToken ct)
    {
        var examinations = db.Examinations.AsNoTracking();
        if (q.Search?.Trim() is { Length: > 0 } search)
            examinations = examinations.Where(e => e.Name.Contains(search) || e.Code.Contains(search));
        if (q.SessionId is { } sessionId) examinations = examinations.Where(e => e.AcademicSessionId == sessionId);
        if (q.Status is { } status) examinations = examinations.Where(e => e.Status == status);
        var ordered = (q.SortBy, q.Descending) switch
        {
            ("code", false) => examinations.OrderBy(e => e.Code),
            ("code", true) => examinations.OrderByDescending(e => e.Code),
            ("name", false) => examinations.OrderBy(e => e.Name),
            ("name", true) => examinations.OrderByDescending(e => e.Name),
            (_, false) => examinations.OrderBy(e => e.StartDate),
            _ => examinations.OrderByDescending(e => e.StartDate)
        };
        return ordered.ThenBy(e => e.Id).Select(e => new ExaminationListItemDto(
            e.Id, e.Code, e.Name, e.AcademicSession.Name, e.StartDate, e.EndDate, e.Status, e.IsRegistrationOpen,
            e.Subjects.Select(s => s.SubjectId).Distinct().Count(),
            db.ExamRegistrations.Count(r => r.ExaminationId == e.Id && r.Status == RegistrationStatus.Registered), e.Programme))
            .ToPagedResultAsync(q, ct);
    }

    public async Task<IReadOnlyList<ExaminationOptionDto>> Handle(GetExaminationOptionsQuery request, CancellationToken ct) =>
        await db.Examinations.AsNoTracking().Where(e => e.Status != ExaminationStatus.Cancelled).OrderByDescending(e => e.StartDate).ThenBy(e => e.Id)
            .Take(200).Select(e => new ExaminationOptionDto(e.Id, e.Code, e.Name, e.Status, e.IsRegistrationOpen)).ToListAsync(ct);

    public async Task<ExaminationDetailDto> Handle(GetExaminationQuery request, CancellationToken ct)
    {
        var e = await db.Examinations.AsNoTracking().Include(x => x.AcademicSession).FirstOrDefaultAsync(x => x.Id == request.Id, ct)
            ?? throw new NotFoundException("Examination");
        var subjects = await db.ExaminationSubjects.AsNoTracking().Where(s => s.ExaminationId == e.Id)
            .OrderBy(s => s.Technology.Name).ThenBy(s => s.Subject.Code)
            .Select(s => new
            {
                s.TechnologyId, Technology = s.Technology.Name,
                Dto = new ExaminationSubjectDto(s.Id, s.SubjectId, s.Subject.Code, s.Subject.Name, s.MaximumMarks, s.PassingMarks,
                    db.RegistrationSubjects.Count(r => r.ExaminationSubjectId == s.Id && r.Registration.Status == RegistrationStatus.Registered))
            }).ToListAsync(ct);
        var candidates = await db.ExamRegistrations.CountAsync(r => r.ExaminationId == e.Id && r.Status == RegistrationStatus.Registered, ct);
        return new ExaminationDetailDto(e.Id, e.Code, e.Name, e.AcademicSessionId, e.AcademicSession.Name, e.StartDate, e.EndDate,
            e.Programme, e.Board, e.Centres, e.Status, e.IsRegistrationOpen, [.. Enum.GetValues<ExaminationStatus>().Where(e.CanMoveTo)], e.IsPlanning, candidates,
            [.. subjects.GroupBy(s => (s.TechnologyId, s.Technology))
                .Select(g => new ExaminationTechnologyDto(g.Key.TechnologyId, g.Key.Technology, [.. g.Select(s => s.Dto)]))],
            e.RowVersion);
    }

    public async Task<IReadOnlyList<ScheduleItemDto>> Handle(GetScheduleQuery request, CancellationToken ct)
    {
        if (!await db.Examinations.AnyAsync(e => e.Id == request.ExaminationId, ct)) throw new NotFoundException("Examination");
        return await db.Papers.AsNoTracking().Where(p => p.ExaminationId == request.ExaminationId)
            .OrderBy(p => p.ExamDate == null).ThenBy(p => p.ExamDate).ThenBy(p => p.StartTime).ThenBy(p => p.Subject.Code).ThenBy(p => p.PaperType)
            .Select(p => new ScheduleItemDto(p.Id, p.Subject.Code, p.Subject.Name, p.PaperType, p.Title, p.ExamDate, p.StartTime, p.DurationMinutes,
                p.Versions.Any(v => v.Status == DocumentStatus.Approved), p.RowVersion)).ToListAsync(ct);
    }
}

internal sealed class ExaminationCommands(IApplicationDbContext db, AuditService audit, ReadinessChecker readiness) :
    IRequestHandler<SaveExaminationCommand, int>, IRequestHandler<SetExaminationSubjectsCommand>,
    IRequestHandler<SetExaminationStatusCommand>, IRequestHandler<SetRegistrationOpenCommand>
{
    public async Task<int> Handle(SaveExaminationCommand c, CancellationToken ct)
    {
        string code = c.Code.Trim().ToUpperInvariant(), name = c.Name.Trim();
        string? programme = c.Programme.NullIfBlank(), board = c.Board.NullIfBlank();
        List<string> centres = [.. c.Centres.Clean().Distinct(StringComparer.OrdinalIgnoreCase)];
        if (await db.Examinations.AnyAsync(e => e.Code == code && e.Id != c.Id, ct))
            throw new ConflictException("An examination with this code already exists.");
        if (!await db.AcademicSessions.AnyAsync(s => s.Id == c.AcademicSessionId, ct)) throw new BusinessRuleException("The selected session does not exist.");

        if (c.Id is null)
        {
            var created = new Examination
            {
                Code = code, Name = name, AcademicSessionId = c.AcademicSessionId, StartDate = c.StartDate, EndDate = c.EndDate, Programme = programme, Board = board, Centres = centres
            };
            db.Examinations.Add(created);
            await db.SaveNewAsync(audit, created, AuditActions.ExaminationCreated, $"Created examination {code}.", new { name, c.StartDate, c.EndDate }, ct);
            return created.Id;
        }
        var e = await db.LoadExaminationAsync(c.Id.Value, ct);
        e.EnsureUnchanged(c.RowVersion);
        e.EnsurePlanning();
        if (await db.Papers.AnyAsync(p => p.ExaminationId == e.Id && (p.ExamDate < c.StartDate || p.ExamDate > c.EndDate), ct))
            throw new BusinessRuleException("Some papers are scheduled outside these dates. Reschedule them first.");
        var removedCentres = e.Centres.Except(centres, StringComparer.OrdinalIgnoreCase).ToList();
        if (centres.Count > 0 && await db.ExamRegistrations.AnyAsync(r => r.ExaminationId == e.Id && r.Status == RegistrationStatus.Registered
                && db.OfficialRollNumbers.Any(o => o.ExaminationId == e.Id && o.RollNumber == r.RollNumber && (o.Centre == null || !centres.Contains(o.Centre))), ct))
            throw new BusinessRuleException("Registered candidates sit at a centre that is not in this list. Keep their centres, or cancel those registrations first.");
        var before = new { e.Code, e.Name, e.AcademicSessionId, e.StartDate, e.EndDate, e.Programme, e.Board, Centres = string.Join("; ", e.Centres) };
        (e.Code, e.Name, e.AcademicSessionId, e.StartDate, e.EndDate) = (code, name, c.AcademicSessionId, c.StartDate, c.EndDate);
        (e.Programme, e.Board, e.Centres) = (programme ?? e.Programme, board ?? e.Board, c.Centres is null ? e.Centres : centres);
        audit.AddFor(e, AuditActions.ExaminationUpdated, $"Updated examination {code}.",
            new { before, after = new { e.Code, e.Name, e.AcademicSessionId, e.StartDate, e.EndDate, e.Programme, e.Board, Centres = string.Join("; ", e.Centres) }, removedCentres });
        await db.SaveChangesAsync(ct);
        return e.Id;
    }

    public async Task Handle(SetExaminationSubjectsCommand c, CancellationToken ct)
    {
        var e = await db.LoadExaminationAsync(c.ExaminationId, ct);
        e.EnsurePlanning();
        var technology = await db.Technologies.FirstOrDefaultAsync(t => t.Id == c.TechnologyId, ct) ?? throw new NotFoundException("Technology");
        var all = await db.ExaminationSubjects.Where(s => s.ExaminationId == e.Id).Include(s => s.Subject).ToListAsync(ct);
        var current = all.Where(s => s.TechnologyId == technology.Id).ToList();
        var requested = c.SubjectIds.Distinct().ToList();
        var removed = current.Where(s => !requested.Contains(s.SubjectId)).ToList();
        var addedIds = requested.Where(id => current.All(s => s.SubjectId != id)).ToList();
        if (removed.Count == 0 && addedIds.Count == 0) return;
        if (e.Status == ExaminationStatus.Scheduled && addedIds.Count == 0 && removed.Count == all.Count)
            throw new BusinessRuleException("A scheduled examination needs at least one subject.");

        var added = await db.Subjects.Where(s => addedIds.Contains(s.Id) && s.IsActive
            && s.Technologies.Any(t => t.TechnologyId == technology.Id)).ToListAsync(ct);
        if (added.Count != addedIds.Count) throw new BusinessRuleException($"Choose active subjects that belong to {technology.Name}.");

        foreach (var subject in removed)
        {
            if (await db.RegistrationSubjects.AnyAsync(r => r.ExaminationSubjectId == subject.Id, ct))
                throw new BusinessRuleException($"{subject.Subject.Name} has registered candidates, so it cannot be removed.");
            if (all.Count(s => s.SubjectId == subject.SubjectId) == 1
                && await db.Papers.AnyAsync(p => p.ExaminationId == e.Id && p.SubjectId == subject.SubjectId, ct))
                throw new BusinessRuleException($"{subject.Subject.Name} has papers in this examination, so it cannot be removed.");
            db.ExaminationSubjects.Remove(subject);
        }
        foreach (var subject in added)
        {
            // A subject shared by several technologies keeps the same marks throughout one examination.
            var existing = all.FirstOrDefault(s => s.SubjectId == subject.Id);
            db.ExaminationSubjects.Add(new ExaminationSubject
            {
                ExaminationId = e.Id, TechnologyId = technology.Id, SubjectId = subject.Id,
                MaximumMarks = existing?.MaximumMarks ?? subject.MaximumMarks, PassingMarks = existing?.PassingMarks ?? subject.PassingMarks
            });
        }
        audit.AddFor(e, AuditActions.ExaminationSubjectsChanged, $"Changed {technology.Name} subjects of {e.Code}.",
            new { added = added.Select(s => s.Code), removed = removed.Select(s => s.Subject.Code) });
        await db.SaveChangesAsync(ct);
    }

    public async Task Handle(SetExaminationStatusCommand c, CancellationToken ct)
    {
        var e = await db.LoadExaminationAsync(c.Id, ct);
        if (e.Status == c.Status) return;
        if (!e.CanMoveTo(c.Status)) throw new BusinessRuleException($"An examination cannot go from {Label(e.Status)} to {Label(c.Status)}.");
        if (c.Status == ExaminationStatus.Scheduled && !await db.ExaminationSubjects.AnyAsync(s => s.ExaminationId == e.Id, ct))
            throw new BusinessRuleException("Add at least one subject before scheduling the examination.");
        if (c.Status == ExaminationStatus.Draft && await db.ExamRegistrations.AnyAsync(r => r.ExaminationId == e.Id, ct))
            throw new BusinessRuleException("Candidates have been registered, so this examination cannot return to draft.");
        if (c.Status == ExaminationStatus.InProgress
            && (await readiness.CheckAsync(e.Id, ct)).Checks.FirstOrDefault(check => !check.IsMet) is { } unmet)
            throw new BusinessRuleException($"The examination cannot be activated yet. {unmet.Label}: {unmet.Problems.FirstOrDefault()}");

        var before = e.Status;
        e.Status = c.Status;
        e.IsRegistrationOpen = false;
        audit.AddFor(e, AuditActions.ExaminationStatusChanged, $"Changed {e.Code} from {Label(before)} to {Label(e.Status)}.");
        await db.SaveChangesAsync(ct);
    }

    public async Task Handle(SetRegistrationOpenCommand c, CancellationToken ct)
    {
        var e = await db.LoadExaminationAsync(c.Id, ct);
        if (e.IsRegistrationOpen == c.IsOpen) return;
        if (c.IsOpen && e.Status != ExaminationStatus.Scheduled)
            throw new BusinessRuleException("Registration can be opened only while the examination is scheduled.");
        e.IsRegistrationOpen = c.IsOpen;
        audit.AddFor(e, c.IsOpen ? AuditActions.ExaminationRegistrationOpened : AuditActions.ExaminationRegistrationClosed,
            $"{(c.IsOpen ? "Opened" : "Closed")} registration for {e.Code}.");
        await db.SaveChangesAsync(ct);
    }

    private static string Label(ExaminationStatus status) => status == ExaminationStatus.InProgress ? "active" : status.ToString().ToLowerInvariant();
}
