using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Security;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Candidates;

/// <summary>A paper of the subject. Candidates share it: nothing is copied per candidate.</summary>
public sealed record SubjectPaperDto(int PaperId, string PaperType, int LatestVersion, DocumentStatus LatestStatus, int? ApprovedVersion);
public sealed record RollNumberSubjectDto(int ExaminationSubjectId, string Code, string Name, bool IsEntered, bool IsRegistered, IReadOnlyList<SubjectPaperDto> Papers);
/// <summary>
/// What the official list says about a roll number. Problems lists what stops registration; CanRegister is true when
/// there are none and the candidate is not registered yet.
/// </summary>
public sealed record RollNumberLookupDto(string RollNumber, string RegistrationNumber, string CandidateName, string? FatherName, int TechnologyId, string Technology,
    string? Centre, int? CandidateId, int? RegistrationId, RegistrationStatus? RegistrationStatus, IReadOnlyList<RollNumberSubjectDto> Subjects,
    IReadOnlyList<string> Problems, bool CanRegister);

public sealed record LookUpRollNumberQuery(int ExaminationId, string RollNumber) : IRequest<RollNumberLookupDto>;
/// <summary>Registers by roll number alone, creating the candidate record from the official list if needed. No subjects means every subject the candidate is entered for.</summary>
public sealed record RegisterRollNumberCommand(int ExaminationId, string RollNumber, IReadOnlyList<int>? ExaminationSubjectIds = null) : IRequest<int>;

internal sealed class LookUpRollNumberValidator : AbstractValidator<LookUpRollNumberQuery>
{
    public LookUpRollNumberValidator() => RuleFor(q => q.RollNumber).Code();
}
internal sealed class RegisterRollNumberValidator : AbstractValidator<RegisterRollNumberCommand>
{
    public RegisterRollNumberValidator() => RuleFor(c => c.RollNumber).Code();
}

internal sealed class RollNumberRegistrationHandlers(IApplicationDbContext db, AuditService audit) :
    IRequestHandler<LookUpRollNumberQuery, RollNumberLookupDto>, IRequestHandler<RegisterRollNumberCommand, int>
{
    public async Task<RollNumberLookupDto> Handle(LookUpRollNumberQuery q, CancellationToken ct)
    {
        var examination = await db.LoadExaminationAsync(q.ExaminationId, ct);
        var roll = q.RollNumber.Trim().ToUpperInvariant();
        var row = await db.OfficialRollNumbers.AsNoTracking().Include(o => o.Technology).FirstOrDefaultAsync(o => o.ExaminationId == examination.Id && o.RollNumber == roll, ct)
            ?? throw new NotFoundException($"Roll number {roll} on the official list of {examination.Code}");
        var candidate = await db.Candidates.AsNoTracking().FirstOrDefaultAsync(c => c.RegistrationNumber == row.RegistrationNumber, ct);
        var registration = candidate is null ? null : await db.ExamRegistrations.AsNoTracking().Include(r => r.Subjects)
            .FirstOrDefaultAsync(r => r.ExaminationId == examination.Id && r.CandidateId == candidate.Id, ct);
        var byRoll = await db.ExamRegistrations.AsNoTracking().Where(r => r.ExaminationId == examination.Id && r.RollNumber == roll && r.CandidateId != (candidate == null ? 0 : candidate.Id))
            .Select(r => r.Candidate.RegistrationNumber).FirstOrDefaultAsync(ct);

        var subjects = await db.ExaminationSubjects.AsNoTracking().Where(s => s.ExaminationId == examination.Id && s.TechnologyId == row.TechnologyId)
            .OrderBy(s => s.Subject.Code).Select(s => new { s.Id, s.SubjectId, s.Subject.Code, s.Subject.Name }).ToListAsync(ct);
        var subjectIds = subjects.Select(s => s.SubjectId).ToList();
        var papers = await db.Papers.AsNoTracking().Where(p => p.ExaminationId == examination.Id && subjectIds.Contains(p.SubjectId)).OrderBy(p => p.PaperType)
            .Select(p => new
            {
                p.SubjectId, Dto = new SubjectPaperDto(p.Id, p.PaperType, p.Versions.Max(v => v.VersionNumber),
                    p.Versions.OrderByDescending(v => v.VersionNumber).Select(v => v.Status).First(),
                    p.Versions.Where(v => v.Status == DocumentStatus.Approved).Select(v => (int?)v.VersionNumber).FirstOrDefault())
            }).ToListAsync(ct);
        var registeredIds = registration?.Status == RegistrationStatus.Registered ? registration.Subjects.Select(s => s.ExaminationSubjectId).ToHashSet() : [];

        var problems = new List<string>();
        if (!examination.IsRegistrationOpen) problems.Add($"Registration for {examination.Code} is closed.");
        if (byRoll is not null) problems.Add($"Roll number {roll} is already used by registration number {byRoll}.");
        if (candidate is { IsActive: false }) problems.Add("The candidate record is inactive.");
        if (candidate is not null && row.FindMismatch(candidate) is { } mismatch) problems.Add(mismatch);
        if (OfficialEntry.FindCentreProblem(examination, row) is { } centre) problems.Add(centre);
        if (!subjects.Any(s => row.IsEnteredFor(s.Code))) problems.Add("The examination has none of the subjects this candidate is entered for.");
        if (registration?.Status == RegistrationStatus.Registered) problems.Add($"Already registered as {registration.RollNumber}.");

        return new RollNumberLookupDto(row.RollNumber, row.RegistrationNumber, row.CandidateName, row.FatherName, row.TechnologyId, row.Technology.Name, row.Centre,
            candidate?.Id, registration?.Id, registration?.Status,
            [.. subjects.Select(s => new RollNumberSubjectDto(s.Id, s.Code, s.Name, row.IsEnteredFor(s.Code), registeredIds.Contains(s.Id),
                [.. papers.Where(p => p.SubjectId == s.SubjectId).Select(p => p.Dto)]))],
            problems, problems.Count == 0);
    }

    public async Task<int> Handle(RegisterRollNumberCommand c, CancellationToken ct)
    {
        var examination = await db.LoadExaminationAsync(c.ExaminationId, ct);
        if (!examination.IsRegistrationOpen) throw new BusinessRuleException($"Registration for {examination.Code} is closed.");
        var roll = c.RollNumber.Trim().ToUpperInvariant();
        var row = await db.OfficialRollNumbers.FirstOrDefaultAsync(o => o.ExaminationId == examination.Id && o.RollNumber == roll, ct)
            ?? throw new BusinessRuleException($"Roll number {roll} is not on the official list of {examination.Code}.");
        if (OfficialEntry.FindCentreProblem(examination, row) is { } centre) throw new BusinessRuleException(centre);
        if (await db.ExamRegistrations.AnyAsync(r => r.ExaminationId == examination.Id && r.RollNumber == roll && r.Candidate.RegistrationNumber != row.RegistrationNumber, ct))
            throw new ConflictException($"Roll number {roll} is already used by another candidate.");

        var candidate = await db.Candidates.FirstOrDefaultAsync(x => x.RegistrationNumber == row.RegistrationNumber, ct);
        if (candidate is null)
            db.Candidates.Add(candidate = new Candidate { RegistrationNumber = row.RegistrationNumber, FullName = row.CandidateName, FatherName = row.FatherName, TechnologyId = row.TechnologyId });
        else if (!candidate.IsActive) throw new BusinessRuleException("This candidate is inactive and cannot be registered.");
        else if (row.FindMismatch(candidate) is { } mismatch) throw new BusinessRuleException(mismatch);

        var entered = await db.ExaminationSubjects.Where(s => s.ExaminationId == examination.Id && s.TechnologyId == row.TechnologyId)
            .Select(s => new { s.Id, s.Subject.Code }).ToListAsync(ct);
        var allowed = entered.Where(s => row.IsEnteredFor(s.Code)).Select(s => s.Id).ToList();
        if (allowed.Count == 0) throw new BusinessRuleException("The examination has none of the subjects this candidate is entered for.");
        var chosen = c.ExaminationSubjectIds is null or { Count: 0 } ? allowed : [.. c.ExaminationSubjectIds.Distinct()];
        if (!chosen.All(allowed.Contains)) throw new BusinessRuleException("Choose only subjects the official list enters this candidate for.");

        var registration = candidate.Id == 0 ? null : await db.ExamRegistrations.Include(r => r.Subjects).FirstOrDefaultAsync(r => r.ExaminationId == examination.Id && r.CandidateId == candidate.Id, ct);
        if (registration?.Status == RegistrationStatus.Registered) throw new ConflictException("This candidate is already registered for this examination.");
        if (registration is null)
            db.ExamRegistrations.Add(registration = new ExamRegistration { ExaminationId = examination.Id, Candidate = candidate, TechnologyId = row.TechnologyId, RollNumber = roll });
        (registration.RollNumber, registration.Status) = (roll, RegistrationStatus.Registered);
        registration.Subjects.Clear();
        foreach (var id in chosen) registration.Subjects.Add(new RegistrationSubject { ExaminationSubjectId = id });
        await db.SaveNewAsync(audit, registration, AuditActions.RegistrationCreated, $"Registered {row.RegistrationNumber} for {examination.Code} as {roll}.",
            new { subjects = chosen.Count, fromOfficialList = true }, ct);
        return registration.Id;
    }
}
