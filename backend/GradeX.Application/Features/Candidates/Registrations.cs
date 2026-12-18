using System.Linq.Expressions;
using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Security;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Candidates;

public sealed record PaperExaminerDto(int PaperId, string PaperType, string? Examiner);
public sealed record RegisteredSubjectDto(int ExaminationSubjectId, string Code, string Name, decimal MaximumMarks, IReadOnlyList<PaperExaminerDto> Papers);
public sealed record RegistrationDetailDto(int Id, int ExaminationId, string ExaminationCode, string ExaminationName, bool IsRegistrationOpen,
    int CandidateId, string RegistrationNumber, string CandidateName, string? FatherName, int TechnologyId, string Technology, string RollNumber,
    RegistrationStatus Status, IReadOnlyList<RegisteredSubjectDto> Subjects, byte[] RowVersion);
public sealed record RegistrationListItemDto(int Id, int CandidateId, string RollNumber, string RegistrationNumber, string CandidateName,
    string ExaminationCode, string Technology, int SubjectCount, RegistrationStatus Status);

public sealed record GetRegistrationsQuery(string? Search = null, int? ExaminationId = null, int? TechnologyId = null, RegistrationStatus? Status = null,
    int Page = 1, int PageSize = 10) : IRequest<PagedResult<RegistrationListItemDto>>, IPagedQuery;
/// <summary>Finds an active registration by its roll number, to verify the number written on an answer book.</summary>
public sealed record FindRegistrationQuery(int ExaminationId, string RollNumber) : IRequest<RegistrationDetailDto>;

/// <summary>An empty subject list registers every subject of the candidate's technology.</summary>
public sealed record RegisterCandidateCommand(int ExaminationId, int CandidateId, string RollNumber, IReadOnlyList<int>? ExaminationSubjectIds) : IRequest<int>;
public sealed record SetRegistrationSubjectsCommand(int Id, IReadOnlyList<int> ExaminationSubjectIds, byte[] RowVersion) : IRequest;
public sealed record CancelRegistrationCommand(int Id) : IRequest;

internal sealed class GetRegistrationsValidator : AbstractValidator<GetRegistrationsQuery>
{
    public GetRegistrationsValidator() { this.AddPagingRules(); RuleFor(q => q.Search).MaximumLength(100); RuleFor(q => q.Status).IsInEnum(); }
}
internal sealed class FindRegistrationValidator : AbstractValidator<FindRegistrationQuery>
{
    public FindRegistrationValidator() => RuleFor(q => q.RollNumber).Code();
}
internal sealed class RegisterCandidateValidator : AbstractValidator<RegisterCandidateCommand>
{
    public RegisterCandidateValidator() => RuleFor(c => c.RollNumber).Code();
}
internal sealed class SetRegistrationSubjectsValidator : AbstractValidator<SetRegistrationSubjectsCommand>
{
    public SetRegistrationSubjectsValidator() => RuleFor(c => c.ExaminationSubjectIds).NotEmpty().WithMessage("Choose at least one subject.");
}

/// <summary>Reads registrations with their subjects and the examiner of each paper.</summary>
public sealed class RegistrationReader(IApplicationDbContext db)
{
    public async Task<IReadOnlyList<RegistrationDetailDto>> ReadAsync(Expression<Func<ExamRegistration, bool>> filter, CancellationToken ct)
    {
        var registrations = await db.ExamRegistrations.AsNoTracking().Where(filter).OrderByDescending(r => r.Id)
            .Include(r => r.Examination).Include(r => r.Candidate).Include(r => r.Technology)
            .Include(r => r.Subjects).ThenInclude(s => s.ExaminationSubject).ThenInclude(s => s.Subject).ToListAsync(ct);
        var examinationIds = registrations.Select(r => r.ExaminationId).Distinct().ToList();
        var papers = await db.Papers.AsNoTracking().Where(p => examinationIds.Contains(p.ExaminationId)).OrderBy(p => p.PaperType)
            .Select(p => new { p.Id, p.ExaminationId, p.SubjectId, p.PaperType }).ToListAsync(ct);
        var subjectIds = registrations.SelectMany(r => r.Subjects).Select(s => s.Id).ToList();
        var examiners = (await db.AnswerBookAllocations.AsNoTracking().Where(a => subjectIds.Contains(a.RegistrationSubjectId))
            .Select(a => new { a.RegistrationSubjectId, a.PaperId, a.Assignment.Examiner.FullName }).ToListAsync(ct))
            .ToDictionary(a => (a.RegistrationSubjectId, a.PaperId), a => a.FullName);

        return [.. registrations.Select(r => new RegistrationDetailDto(r.Id, r.ExaminationId, r.Examination.Code, r.Examination.Name,
            r.Examination.IsRegistrationOpen, r.CandidateId, r.Candidate.RegistrationNumber, r.Candidate.FullName, r.Candidate.FatherName,
            r.TechnologyId, r.Technology.Name, r.RollNumber, r.Status,
            [.. r.Subjects.OrderBy(s => s.ExaminationSubject.Subject.Code).Select(s => new RegisteredSubjectDto(
                s.ExaminationSubjectId, s.ExaminationSubject.Subject.Code, s.ExaminationSubject.Subject.Name, s.ExaminationSubject.MaximumMarks,
                [.. papers.Where(p => p.ExaminationId == r.ExaminationId && p.SubjectId == s.ExaminationSubject.SubjectId)
                    .Select(p => new PaperExaminerDto(p.Id, p.PaperType, examiners.GetValueOrDefault((s.Id, p.Id))))]))],
            r.RowVersion))];
    }
}

internal sealed class RegistrationHandlers(IApplicationDbContext db, RegistrationReader reader, AuditService audit) :
    IRequestHandler<GetRegistrationsQuery, PagedResult<RegistrationListItemDto>>, IRequestHandler<FindRegistrationQuery, RegistrationDetailDto>,
    IRequestHandler<RegisterCandidateCommand, int>, IRequestHandler<SetRegistrationSubjectsCommand>, IRequestHandler<CancelRegistrationCommand>
{
    public Task<PagedResult<RegistrationListItemDto>> Handle(GetRegistrationsQuery q, CancellationToken ct)
    {
        var registrations = db.ExamRegistrations.AsNoTracking();
        if (q.Search?.Trim() is { Length: > 0 } search)
            registrations = registrations.Where(r => r.RollNumber.StartsWith(search) || r.Candidate.RegistrationNumber.Contains(search) || r.Candidate.FullName.Contains(search));
        if (q.ExaminationId is { } examinationId) registrations = registrations.Where(r => r.ExaminationId == examinationId);
        if (q.TechnologyId is { } technologyId) registrations = registrations.Where(r => r.TechnologyId == technologyId);
        if (q.Status is { } status) registrations = registrations.Where(r => r.Status == status);
        return registrations.OrderByDescending(r => r.ExaminationId).ThenBy(r => r.RollNumber.Length).ThenBy(r => r.RollNumber)
            .Select(r => new RegistrationListItemDto(r.Id, r.CandidateId, r.RollNumber, r.Candidate.RegistrationNumber, r.Candidate.FullName,
                r.Examination.Code, r.Technology.Name, r.Subjects.Count, r.Status)).ToPagedResultAsync(q, ct);
    }

    public async Task<RegistrationDetailDto> Handle(FindRegistrationQuery q, CancellationToken ct)
    {
        var roll = q.RollNumber.Trim();
        return (await reader.ReadAsync(r => r.ExaminationId == q.ExaminationId && r.RollNumber == roll && r.Status == RegistrationStatus.Registered, ct))
            .FirstOrDefault() ?? throw new NotFoundException("A registration with this roll number");
    }

    public async Task<int> Handle(RegisterCandidateCommand c, CancellationToken ct)
    {
        var examination = await LoadOpenExaminationAsync(c.ExaminationId, ct);
        var candidate = await db.Candidates.FirstOrDefaultAsync(x => x.Id == c.CandidateId, ct) ?? throw new NotFoundException("Candidate");
        if (!candidate.IsActive) throw new BusinessRuleException("This candidate is inactive and cannot be registered.");

        var roll = c.RollNumber.Trim().ToUpperInvariant();
        var official = await db.OfficialRollNumbers.FirstOrDefaultAsync(o => o.ExaminationId == examination.Id && o.RollNumber == roll, ct)
            ?? throw new BusinessRuleException($"Roll number {roll} is not on the official list of {examination.Code}.");
        if (official.FindMismatch(candidate) is { } mismatch) throw new BusinessRuleException(mismatch);
        if (OfficialEntry.FindCentreProblem(examination, official) is { } centre) throw new BusinessRuleException(centre);

        var registration = await db.ExamRegistrations.Include(r => r.Subjects)
            .FirstOrDefaultAsync(r => r.ExaminationId == examination.Id && r.CandidateId == candidate.Id, ct);
        if (registration?.Status == RegistrationStatus.Registered) throw new ConflictException("This candidate is already registered for this examination.");

        var subjectIds = await ResolveSubjectsAsync(examination.Id, candidate.TechnologyId, c.ExaminationSubjectIds, official, ct);
        if (registration is null)
            db.ExamRegistrations.Add(registration = new ExamRegistration
            {
                ExaminationId = examination.Id, CandidateId = candidate.Id, TechnologyId = candidate.TechnologyId, RollNumber = roll
            });
        registration.RollNumber = roll;
        registration.Status = RegistrationStatus.Registered;
        ReplaceSubjects(registration, subjectIds);
        await db.SaveNewAsync(audit, registration, AuditActions.RegistrationCreated, $"Registered {candidate.RegistrationNumber} for {examination.Code} as {roll}.",
            new { subjects = subjectIds.Count }, ct);
        return registration.Id;
    }

    public async Task Handle(SetRegistrationSubjectsCommand c, CancellationToken ct)
    {
        var registration = await LoadAsync(c.Id, ct);
        registration.EnsureUnchanged(c.RowVersion);
        var official = await db.OfficialRollNumbers.FirstOrDefaultAsync(o => o.ExaminationId == registration.ExaminationId && o.RollNumber == registration.RollNumber, ct);
        var requested = await ResolveSubjectsAsync(registration.ExaminationId, registration.TechnologyId, c.ExaminationSubjectIds, official, ct);
        await ReleaseAllocationsAsync(registration.Subjects.Where(s => !requested.Contains(s.ExaminationSubjectId)), ct);
        var (added, removed) = ReplaceSubjects(registration, requested);
        if (added.Count == 0 && removed.Count == 0) return;
        audit.AddFor(registration, AuditActions.RegistrationSubjectsChanged, $"Changed the subjects of roll number {registration.RollNumber}.", new { added, removed });
        await db.SaveChangesAsync(ct);
    }

    public async Task Handle(CancelRegistrationCommand c, CancellationToken ct)
    {
        var registration = await LoadAsync(c.Id, ct);
        await ReleaseAllocationsAsync(registration.Subjects, ct);
        registration.Status = RegistrationStatus.Cancelled;
        audit.AddFor(registration, AuditActions.RegistrationCancelled, $"Cancelled the registration of roll number {registration.RollNumber}.");
        await db.SaveChangesAsync(ct);
    }

    private static (List<int> Added, List<int> Removed) ReplaceSubjects(ExamRegistration registration, List<int> requested)
    {
        var removed = registration.Subjects.Where(s => !requested.Contains(s.ExaminationSubjectId)).ToList();
        var added = requested.Where(id => registration.Subjects.All(s => s.ExaminationSubjectId != id)).ToList();
        foreach (var subject in removed) registration.Subjects.Remove(subject);
        foreach (var id in added) registration.Subjects.Add(new RegistrationSubject { ExaminationSubjectId = id });
        return (added, [.. removed.Select(s => s.ExaminationSubjectId)]);
    }

    private async Task<ExamRegistration> LoadAsync(int id, CancellationToken ct)
    {
        var registration = await db.ExamRegistrations.Include(r => r.Subjects).FirstOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new NotFoundException("Registration");
        await LoadOpenExaminationAsync(registration.ExaminationId, ct);
        if (registration.Status == RegistrationStatus.Cancelled) throw new BusinessRuleException("This registration has been cancelled.");
        return registration;
    }

    private async Task<Examination> LoadOpenExaminationAsync(int id, CancellationToken ct)
    {
        var examination = await db.LoadExaminationAsync(id, ct);
        return examination.IsRegistrationOpen ? examination : throw new BusinessRuleException($"Registration for {examination.Code} is closed.");
    }

    /// <summary>Only subjects the examination offers for the technology, and that the official list enters the candidate for.</summary>
    private async Task<List<int>> ResolveSubjectsAsync(int examinationId, int technologyId, IReadOnlyList<int>? requested, OfficialRollNumber? official, CancellationToken ct)
    {
        var offered = (await db.ExaminationSubjects.Where(s => s.ExaminationId == examinationId && s.TechnologyId == technologyId).Select(s => new { s.Id, s.Subject.Code }).ToListAsync(ct))
            .Where(s => official is null || official.IsEnteredFor(s.Code)).Select(s => s.Id).ToList();
        if (offered.Count == 0) throw new BusinessRuleException("This examination has none of the candidate's subjects for their technology.");
        if (requested is null or { Count: 0 }) return offered;
        var ids = requested.Distinct().ToList();
        return ids.All(offered.Contains) ? ids : throw new BusinessRuleException("Choose only subjects the examination offers and the official list enters the candidate for.");
    }

    private async Task ReleaseAllocationsAsync(IEnumerable<RegistrationSubject> subjects, CancellationToken ct)
    {
        var ids = subjects.Select(s => s.Id).ToList();
        db.AnswerBookAllocations.RemoveRange(await db.AnswerBookAllocations.Where(a => ids.Contains(a.RegistrationSubjectId)).ToListAsync(ct));
    }
}
