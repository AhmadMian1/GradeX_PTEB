using GradeX.Application.Common;
using GradeX.Domain.Academics;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Examinations;

/// <summary>One activation condition. Problems lists what still stops it, at most 20 lines.</summary>
public sealed record ReadinessCheckDto(string Key, string Label, bool IsMet, IReadOnlyList<string> Problems);
public sealed record ReadinessPaperDto(int PaperId, string SubjectCode, string SubjectName, string PaperType, int? ApprovedVersion, bool HasUpload,
    bool StructureConfirmed, bool KeyApproved, bool RubricApproved, int Candidates);
/// <summary>CanActivate: every check is met and the examination is scheduled.</summary>
public sealed record ReadinessDto(int ExaminationId, string Code, string Name, ExaminationStatus Status, bool CanActivate, IReadOnlyList<ReadinessCheckDto> Checks,
    IReadOnlyList<ReadinessPaperDto> Papers, int Candidates);
public sealed record GetReadinessQuery(int ExaminationId) : IRequest<ReadinessDto>;

/// <summary>The nine conditions an examination must meet before it becomes active. The activation screen and the status change both use it.</summary>
public sealed class ReadinessChecker(IApplicationDbContext db)
{
    private const int MaximumProblems = 20;

    public async Task<ReadinessDto> CheckAsync(int examinationId, CancellationToken ct)
    {
        var e = await db.Examinations.AsNoTracking().FirstOrDefaultAsync(x => x.Id == examinationId, ct) ?? throw new NotFoundException("Examination");
        var subjects = await db.ExaminationSubjects.AsNoTracking().Where(s => s.ExaminationId == e.Id)
            .Select(s => new { s.Id, s.SubjectId, s.Subject.Code, s.Subject.Name, s.TechnologyId }).ToListAsync(ct);
        var papers = await db.Papers.AsNoTracking().Where(p => p.ExaminationId == e.Id).Include(p => p.Subject).Include(p => p.Versions).ThenInclude(v => v.SourceUpload)
            .OrderBy(p => p.Subject.Code).ThenBy(p => p.PaperType).ToListAsync(ct);
        var approvedIds = papers.SelectMany(p => p.Versions).Where(v => v.Status == DocumentStatus.Approved).Select(v => v.Id).ToList();
        var keys = await db.AnswerKeys.Where(k => approvedIds.Contains(k.PaperVersionId) && k.Status == DocumentStatus.Approved).Select(k => k.PaperVersionId).ToListAsync(ct);
        var rubrics = await db.MarkingRubrics.Where(r => approvedIds.Contains(r.PaperVersionId) && r.Status == DocumentStatus.Approved).Select(r => r.PaperVersionId).ToListAsync(ct);
        var sitting = (await db.RegistrationSubjects.Where(s => s.ExaminationSubject.ExaminationId == e.Id && s.Registration.Status == RegistrationStatus.Registered)
            .Select(s => s.ExaminationSubject.SubjectId).ToListAsync(ct)).CountBy(id => id).ToDictionary(x => x.Key, x => x.Value);

        var rows = papers.Select(p =>
        {
            var approved = p.Versions.FirstOrDefault(v => v.Status == DocumentStatus.Approved);
            var current = approved ?? p.Versions.MaxBy(v => v.VersionNumber)!;
            return new ReadinessPaperDto(p.Id, p.Subject.Code, p.Subject.Name, p.PaperType, approved?.VersionNumber, current.SourceUploadId is not null,
                approved?.StructureConfirmedAt is not null, approved is not null && keys.Contains(approved.Id), approved is not null && rubrics.Contains(approved.Id),
                sitting.GetValueOrDefault(p.SubjectId));
        }).ToList();
        string Name(ReadinessPaperDto p) => $"{p.SubjectCode} paper {p.PaperType}";

        var checks = new List<ReadinessCheckDto>();
        void Add(string key, string label, IEnumerable<string> problems)
        {
            var list = problems.ToList();
            checks.Add(new ReadinessCheckDto(key, label, list.Count == 0, list.Count <= MaximumProblems ? list : [.. list.Take(MaximumProblems), $"…and {list.Count - MaximumProblems} more."]));
        }

        var info = new List<string>();
        if (e.Programme is null) info.Add("Enter the programme or level.");
        if (e.Board is null) info.Add("Enter the board or region.");
        if (subjects.Count == 0) info.Add("Add at least one subject.");
        info.AddRange(subjects.DistinctBy(s => s.SubjectId).Where(s => papers.All(p => p.SubjectId != s.SubjectId)).Select(s => $"{s.Code} {s.Name} has no paper."));
        info.AddRange(papers.Where(p => p.ExamDate is null || p.StartTime is null).Select(p => $"{p.Subject.Code} paper {p.PaperType} needs a date and start time."));
        Add("information", "Examination information is complete", info);

        Add("upload", "The official question paper of every paper is uploaded", rows.Where(r => !r.HasUpload).Select(r => $"{Name(r)} has no uploaded original."));
        var pending = await db.PaperUploads.Where(u => u.Paper!.ExaminationId == e.Id && u.Status != PaperUploadStatus.Verified && u.Status != PaperUploadStatus.Discarded)
            .Select(u => u.FileName).ToListAsync(ct);
        Add("verified", "Extracted examination details are verified",
            pending.Select(f => $"{f} is waiting for review.").Concat(rows.Where(r => !r.HasUpload).Select(r => $"{Name(r)}: nothing has been verified yet.")));
        Add("approved", "Each paper has an approved version", rows.Where(r => r.ApprovedVersion is null).Select(r => $"{Name(r)} has no approved version."));
        Add("structure", "The question structure is confirmed", rows.Where(r => !r.StructureConfirmed).Select(r => $"{Name(r)}: the approved version has no confirmed question structure."));
        Add("registrations", "Candidate registrations are valid", await RegistrationProblemsAsync(e, ct));
        Add("answerKeys", "Answer keys are approved", rows.Where(r => !r.KeyApproved).Select(r => $"{Name(r)} has no approved answer key."));
        Add("rubrics", "Marking rubrics are approved", rows.Where(r => !r.RubricApproved).Select(r => $"{Name(r)} has no approved marking rubric."));
        // The AI's marks count only once someone checks them and a Super Admin, never the checker, approves them.
        var superAdmins = await ActiveHoldersAsync(SystemRoles.SuperAdminId, ct);
        var examAdmins = await ActiveHoldersAsync(SystemRoles.ExamAdminId, ct);
        Add("control", "Marks can be checked and approved (Physical Examination Control)",
            superAdmins == 0 ? ["No active Super Admin can approve the marks."]
            : examAdmins == 0 && superAdmins < 2 ? ["Nobody else can check the marks: add an active Exam Admin under Users."] : []);

        var candidates = await db.ExamRegistrations.CountAsync(r => r.ExaminationId == e.Id && r.Status == RegistrationStatus.Registered, ct);
        return new ReadinessDto(e.Id, e.Code, e.Name, e.Status, e.Status == ExaminationStatus.Scheduled && checks.All(c => c.IsMet), checks, rows, candidates);
    }

    private Task<int> ActiveHoldersAsync(int roleId, CancellationToken ct) =>
        db.Users.CountAsync(u => u.IsActive && u.UserRoles.Any(r => r.RoleId == roleId && r.Role.IsActive), ct);

    private async Task<List<string>> RegistrationProblemsAsync(Examination e, CancellationToken ct)
    {
        var problems = new List<string>();
        var registrations = await db.ExamRegistrations.AsNoTracking().Where(r => r.ExaminationId == e.Id && r.Status == RegistrationStatus.Registered)
            .Include(r => r.Candidate).Include(r => r.Subjects).ThenInclude(s => s.ExaminationSubject).ThenInclude(s => s.Subject).ToListAsync(ct);
        if (registrations.Count == 0) return ["No candidates are registered."];
        var official = (await db.OfficialRollNumbers.AsNoTracking().Where(o => o.ExaminationId == e.Id).ToListAsync(ct)).ToDictionary(o => o.RollNumber, StringComparer.OrdinalIgnoreCase);
        foreach (var r in registrations.OrderBy(r => r.RollNumber.Length).ThenBy(r => r.RollNumber))
        {
            if (!official.TryGetValue(r.RollNumber, out var row)) { problems.Add($"{r.RollNumber} is not on the official list."); continue; }
            if (row.FindMismatch(r.Candidate) is { } mismatch) problems.Add(mismatch);
            if (r.Subjects.Count == 0) problems.Add($"{r.RollNumber} has no subjects.");
            if (e.Centres.Count > 0 && (row.Centre is null || !e.Centres.Contains(row.Centre, StringComparer.OrdinalIgnoreCase)))
                problems.Add($"{r.RollNumber} sits at {row.Centre ?? "no centre"}, which is not one of the examination's centres.");
            problems.AddRange(r.Subjects.Where(s => !row.IsEnteredFor(s.ExaminationSubject.Subject.Code))
                .Select(s => $"{r.RollNumber} is registered for {s.ExaminationSubject.Subject.Code}, but the official list does not enter them for it."));
        }
        return problems;
    }
}

internal sealed class GetReadinessHandler(ReadinessChecker checker) : IRequestHandler<GetReadinessQuery, ReadinessDto>
{
    public Task<ReadinessDto> Handle(GetReadinessQuery q, CancellationToken ct) => checker.CheckAsync(q.ExaminationId, ct);
}
