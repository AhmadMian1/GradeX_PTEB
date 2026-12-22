using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Features.Users;
using GradeX.Application.Security;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using GradeX.Domain.Evaluation;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Assignments;

public sealed record AssignmentDto(int Id, int ExaminerId, string Examiner, int ExaminationId, string ExaminationCode, int PaperId, string SubjectCode, string SubjectName,
    string PaperType, int PaperVersion, int Workload, int Allocated, DateOnly AssignedOn, AssignmentStatus Status, byte[] RowVersion);
/// <summary>Books is how many answer books the paper has in total; Unallocated how many still need an examiner.</summary>
public sealed record AssignmentDetailDto(AssignmentDto Assignment, IReadOnlyList<AssignmentStatus> NextStatuses, int Books, int Unallocated);
public sealed record AllocatedBookDto(int Id, string RollNumber, string Technology);
public sealed record ExaminerOptionDto(int Id, string Name, string Username, int OpenAssignments, int OpenWorkload);
public sealed record AssignablePaperDto(int PaperId, string Name);

public sealed record GetAssignmentsQuery(string? Search = null, int? ExaminationId = null, int? ExaminerId = null, AssignmentStatus? Status = null,
    int Page = 1, int PageSize = 10) : IRequest<PagedResult<AssignmentDto>>, IPagedQuery;
/// <summary>The signed-in examiner's own work.</summary>
public sealed record GetMyAssignmentsQuery(int Page = 1, int PageSize = 10) : IRequest<PagedResult<AssignmentDto>>, IPagedQuery;
public sealed record GetAssignmentQuery(int Id) : IRequest<AssignmentDetailDto>;
public sealed record GetAllocatedBooksQuery(int AssignmentId, string? Search = null, int Page = 1, int PageSize = 10) : IRequest<PagedResult<AllocatedBookDto>>, IPagedQuery;
public sealed record GetExaminerOptionsQuery : IRequest<IReadOnlyList<ExaminerOptionDto>>;
/// <summary>Papers with an approved version in an examination that is still open.</summary>
public sealed record GetAssignablePapersQuery(int ExaminationId) : IRequest<IReadOnlyList<AssignablePaperDto>>;

public sealed record CreateAssignmentCommand(int ExaminerId, int PaperId, int Workload, DateOnly? AssignedOn) : IRequest<int>;
public sealed record UpdateAssignmentCommand(int Id, int Workload, DateOnly AssignedOn, byte[] RowVersion) : IRequest;
public sealed record SetAssignmentStatusCommand(int Id, AssignmentStatus Status) : IRequest;
/// <summary>Gives the examiner the next unallocated books in roll number order, up to the workload. Returns how many were added.</summary>
public sealed record AllocateBooksCommand(int AssignmentId, string? FromRollNumber, string? ToRollNumber) : IRequest<int>;
/// <summary>Takes back all books. Returns how many were released.</summary>
public sealed record ReleaseBooksCommand(int AssignmentId) : IRequest<int>;

internal sealed class GetAssignmentsValidator : AbstractValidator<GetAssignmentsQuery>
{
    public GetAssignmentsValidator() { this.AddPagingRules(); RuleFor(q => q.Search).MaximumLength(100); RuleFor(q => q.Status).IsInEnum(); }
}
internal sealed class GetMyAssignmentsValidator : AbstractValidator<GetMyAssignmentsQuery>
{
    public GetMyAssignmentsValidator() => this.AddPagingRules();
}
internal sealed class GetAllocatedBooksValidator : AbstractValidator<GetAllocatedBooksQuery>
{
    public GetAllocatedBooksValidator() { this.AddPagingRules(); RuleFor(q => q.Search).MaximumLength(20); }
}
internal sealed class CreateAssignmentValidator : AbstractValidator<CreateAssignmentCommand>
{
    public CreateAssignmentValidator() => RuleFor(c => c.Workload).InclusiveBetween(1, 5000);
}
internal sealed class UpdateAssignmentValidator : AbstractValidator<UpdateAssignmentCommand>
{
    public UpdateAssignmentValidator() { RuleFor(c => c.Workload).InclusiveBetween(1, 5000); RuleFor(c => c.AssignedOn).NotEmpty(); }
}
internal sealed class SetAssignmentStatusValidator : AbstractValidator<SetAssignmentStatusCommand>
{
    public SetAssignmentStatusValidator() => RuleFor(c => c.Status).IsInEnum();
}
internal sealed class AllocateBooksValidator : AbstractValidator<AllocateBooksCommand>
{
    public AllocateBooksValidator() { RuleFor(c => c.FromRollNumber).MaximumLength(20); RuleFor(c => c.ToRollNumber).MaximumLength(20); }
}

internal static class AssignmentMapping
{
    public static IQueryable<AssignmentDto> SelectDto(this IQueryable<ExaminerAssignment> assignments) => assignments.Select(a => new AssignmentDto(
        a.Id, a.ExaminerId, a.Examiner.FullName, a.PaperVersion.Paper.ExaminationId, a.PaperVersion.Paper.Examination.Code, a.PaperVersion.PaperId,
        a.PaperVersion.Paper.Subject.Code, a.PaperVersion.Paper.Subject.Name, a.PaperVersion.Paper.PaperType, a.PaperVersion.VersionNumber,
        a.Workload, a.Allocations.Count, a.AssignedOn, a.Status, a.RowVersion));

    /// <summary>Registered candidates who sit this paper.</summary>
    public static IQueryable<RegistrationSubject> SittingPaper(this IQueryable<RegistrationSubject> subjects, int examinationId, int subjectId) =>
        subjects.Where(s => s.ExaminationSubject.ExaminationId == examinationId && s.ExaminationSubject.SubjectId == subjectId
            && s.Registration.Status == RegistrationStatus.Registered);
}

internal sealed class AssignmentQueries(IApplicationDbContext db, ICurrentUser currentUser) :
    IRequestHandler<GetAssignmentsQuery, PagedResult<AssignmentDto>>, IRequestHandler<GetMyAssignmentsQuery, PagedResult<AssignmentDto>>,
    IRequestHandler<GetAssignmentQuery, AssignmentDetailDto>, IRequestHandler<GetAllocatedBooksQuery, PagedResult<AllocatedBookDto>>,
    IRequestHandler<GetExaminerOptionsQuery, IReadOnlyList<ExaminerOptionDto>>, IRequestHandler<GetAssignablePapersQuery, IReadOnlyList<AssignablePaperDto>>
{
    public Task<PagedResult<AssignmentDto>> Handle(GetAssignmentsQuery q, CancellationToken ct)
    {
        var assignments = db.ExaminerAssignments.AsNoTracking();
        if (q.Search?.Trim() is { Length: > 0 } search)
            assignments = assignments.Where(a => a.Examiner.FullName.Contains(search) || a.PaperVersion.Paper.Subject.Name.Contains(search)
                || a.PaperVersion.Paper.Subject.Code.Contains(search));
        if (q.ExaminationId is { } examinationId) assignments = assignments.Where(a => a.PaperVersion.Paper.ExaminationId == examinationId);
        if (q.ExaminerId is { } examinerId) assignments = assignments.Where(a => a.ExaminerId == examinerId);
        if (q.Status is { } status) assignments = assignments.Where(a => a.Status == status);
        return assignments.OrderByDescending(a => a.Id).SelectDto().ToPagedResultAsync(q, ct);
    }

    public Task<PagedResult<AssignmentDto>> Handle(GetMyAssignmentsQuery q, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        return db.ExaminerAssignments.AsNoTracking().Where(a => a.ExaminerId == userId && a.Status != AssignmentStatus.Cancelled)
            .OrderByDescending(a => a.Id).SelectDto().ToPagedResultAsync(q, ct);
    }

    public async Task<AssignmentDetailDto> Handle(GetAssignmentQuery q, CancellationToken ct)
    {
        var assignment = await db.ExaminerAssignments.AsNoTracking().Include(a => a.PaperVersion).ThenInclude(v => v.Paper).FirstOrDefaultAsync(a => a.Id == q.Id, ct)
            ?? throw new NotFoundException("Assignment");
        var paper = assignment.PaperVersion.Paper;
        var books = await db.RegistrationSubjects.SittingPaper(paper.ExaminationId, paper.SubjectId).CountAsync(ct);
        var allocated = await db.AnswerBookAllocations.CountAsync(a => a.PaperId == paper.Id, ct);
        return new AssignmentDetailDto(await db.ExaminerAssignments.AsNoTracking().Where(a => a.Id == q.Id).SelectDto().FirstAsync(ct),
            [.. Enum.GetValues<AssignmentStatus>().Where(assignment.CanMoveTo)], books, books - allocated);
    }

    public Task<PagedResult<AllocatedBookDto>> Handle(GetAllocatedBooksQuery q, CancellationToken ct)
    {
        var books = db.AnswerBookAllocations.AsNoTracking().Where(a => a.AssignmentId == q.AssignmentId);
        if (q.Search?.Trim() is { Length: > 0 } search) books = books.Where(a => a.RegistrationSubject.Registration.RollNumber.StartsWith(search));
        return books.OrderBy(a => a.RegistrationSubject.Registration.RollNumber.Length).ThenBy(a => a.RegistrationSubject.Registration.RollNumber)
            .Select(a => new AllocatedBookDto(a.Id, a.RegistrationSubject.Registration.RollNumber, a.RegistrationSubject.Registration.Technology.Name)).ToPagedResultAsync(q, ct);
    }

    public async Task<IReadOnlyList<ExaminerOptionDto>> Handle(GetExaminerOptionsQuery request, CancellationToken ct) =>
        await db.Users.AsNoTracking().Where(u => u.IsActive && u.UserRoles.Any(r => r.RoleId == SystemRoles.ExaminerId)).OrderBy(u => u.FullName).ThenBy(u => u.Id)
            .Select(u => new ExaminerOptionDto(u.Id, u.FullName, u.Username,
                db.ExaminerAssignments.Count(a => a.ExaminerId == u.Id && (a.Status == AssignmentStatus.Assigned || a.Status == AssignmentStatus.InProgress)),
                db.ExaminerAssignments.Where(a => a.ExaminerId == u.Id && (a.Status == AssignmentStatus.Assigned || a.Status == AssignmentStatus.InProgress)).Sum(a => a.Workload)))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<AssignablePaperDto>> Handle(GetAssignablePapersQuery q, CancellationToken ct) =>
        await db.Papers.AsNoTracking().Where(p => p.ExaminationId == q.ExaminationId && p.Versions.Any(v => v.Status == DocumentStatus.Approved))
            .OrderBy(p => p.Subject.Code).ThenBy(p => p.PaperType)
            .Select(p => new AssignablePaperDto(p.Id, p.Subject.Code + " " + p.Subject.Name + ", paper " + p.PaperType)).ToListAsync(ct);
}

internal sealed class AssignmentCommands(IApplicationDbContext db, AuditService audit, ICurrentUser currentUser, TimeProvider clock) :
    IRequestHandler<CreateAssignmentCommand, int>, IRequestHandler<UpdateAssignmentCommand>, IRequestHandler<SetAssignmentStatusCommand>,
    IRequestHandler<AllocateBooksCommand, int>, IRequestHandler<ReleaseBooksCommand, int>
{
    public async Task<int> Handle(CreateAssignmentCommand c, CancellationToken ct)
    {
        var examiner = await db.Users.Where(u => u.Id == c.ExaminerId && u.IsActive && u.UserRoles.Any(r => r.RoleId == SystemRoles.ExaminerId)).FirstOrDefaultAsync(ct)
            ?? throw new BusinessRuleException("Choose an active user who holds the Examiner role.");
        var version = await db.PaperVersions.Include(v => v.Paper).ThenInclude(p => p.Examination)
            .FirstOrDefaultAsync(v => v.PaperId == c.PaperId && v.Status == DocumentStatus.Approved, ct)
            ?? throw new BusinessRuleException("Examiners can be assigned only to a paper with an approved version.");
        version.Paper.Examination.EnsureNotFinished();
        if (await db.ExaminerAssignments.AnyAsync(a => a.ExaminerId == examiner.Id && a.PaperVersion.PaperId == c.PaperId && a.Status != AssignmentStatus.Cancelled, ct))
            throw new ConflictException($"{examiner.FullName} is already assigned to this paper. Change the workload of that assignment instead.");

        var assignment = new ExaminerAssignment
        {
            ExaminerId = examiner.Id, PaperVersionId = version.Id, Workload = c.Workload,
            AssignedOn = c.AssignedOn ?? DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime)
        };
        db.ExaminerAssignments.Add(assignment);
        await db.InTransactionAsync(async () =>
        {
            await db.SaveChangesAsync(ct);
            audit.Add(AuditActions.AssignmentCreated, $"Assigned {examiner.Username} to {version.Paper.Title}.", target: examiner,
                entityType: nameof(ExaminerAssignment), entityId: assignment.Id.ToString(), details: new { c.Workload });
            await db.SaveChangesAsync(ct);
        }, ct);
        return assignment.Id;
    }

    public async Task Handle(UpdateAssignmentCommand c, CancellationToken ct)
    {
        var assignment = await LoadOpenAsync(c.Id, ct);
        assignment.EnsureUnchanged(c.RowVersion);
        var allocated = await db.AnswerBookAllocations.CountAsync(a => a.AssignmentId == assignment.Id, ct);
        if (c.Workload < allocated) throw new BusinessRuleException($"{allocated} answer books are already allocated. Release some before lowering the workload.");
        var before = new { assignment.Workload, assignment.AssignedOn };
        (assignment.Workload, assignment.AssignedOn) = (c.Workload, c.AssignedOn);
        Audit(assignment, AuditActions.AssignmentUpdated, "Updated the assignment of", new { before, after = new { assignment.Workload, assignment.AssignedOn } });
        await db.SaveChangesAsync(ct);
    }

    public async Task Handle(SetAssignmentStatusCommand c, CancellationToken ct)
    {
        var assignment = await LoadAsync(c.Id, ct);
        if (assignment.Status == c.Status) return;
        if (!assignment.CanMoveTo(c.Status)) throw new BusinessRuleException("The assignment cannot change to this status from its current one.");
        var released = 0;
        if (c.Status == AssignmentStatus.Cancelled)
        {
            // The books go back to the pool so another examiner can take them, except those whose marks are already submitted.
            var books = await db.AnswerBookAllocations.Where(a => a.AssignmentId == assignment.Id && !db.MarkSheets.Any(s => s.Status == MarkSheetStatus.Submitted
                && s.AnswerBook.RegistrationSubjectId == a.RegistrationSubjectId && s.AnswerBook.PaperId == a.PaperId)).ToListAsync(ct);
            db.AnswerBookAllocations.RemoveRange(books);
            released = books.Count;
        }
        var before = assignment.Status;
        assignment.Status = c.Status;
        Audit(assignment, AuditActions.AssignmentStatusChanged, $"Changed to {c.Status} the assignment of", new { before = before.ToString(), after = c.Status.ToString(), released });
        await db.SaveChangesAsync(ct);
    }

    public async Task<int> Handle(AllocateBooksCommand c, CancellationToken ct)
    {
        var assignment = await LoadOpenAsync(c.AssignmentId, ct);
        var paper = assignment.PaperVersion.Paper;
        var room = assignment.Workload - await db.AnswerBookAllocations.CountAsync(a => a.AssignmentId == assignment.Id, ct);
        if (room <= 0) throw new BusinessRuleException("This examiner's workload is full.");

        var books = db.RegistrationSubjects.SittingPaper(paper.ExaminationId, paper.SubjectId)
            .Where(s => !db.AnswerBookAllocations.Any(a => a.RegistrationSubjectId == s.Id && a.PaperId == paper.Id));
        // Comparing the length first puts roll number 99 before 100.
        if (c.FromRollNumber.NullIfBlank() is { } from)
            books = books.Where(s => s.Registration.RollNumber.Length > from.Length
                || s.Registration.RollNumber.Length == from.Length && string.Compare(s.Registration.RollNumber, from) >= 0);
        if (c.ToRollNumber.NullIfBlank() is { } to)
            books = books.Where(s => s.Registration.RollNumber.Length < to.Length
                || s.Registration.RollNumber.Length == to.Length && string.Compare(s.Registration.RollNumber, to) <= 0);
        var ids = await books.OrderBy(s => s.Registration.RollNumber.Length).ThenBy(s => s.Registration.RollNumber).Take(room).Select(s => s.Id).ToListAsync(ct);
        if (ids.Count == 0) throw new BusinessRuleException("There are no unallocated answer books in this range.");

        var now = clock.GetUtcNow().UtcDateTime;
        db.AnswerBookAllocations.AddRange(ids.Select(id => new AnswerBookAllocation
        {
            AssignmentId = assignment.Id, RegistrationSubjectId = id, PaperId = paper.Id, AllocatedAt = now, AllocatedBy = currentUser.UserId
        }));
        assignment.LastAllocatedAt = now;
        Audit(assignment, AuditActions.AssignmentBooksAllocated, $"Allocated {ids.Count} answer books to", new { c.FromRollNumber, c.ToRollNumber, ids.Count });
        await db.SaveChangesAsync(ct);
        return ids.Count;
    }

    public async Task<int> Handle(ReleaseBooksCommand c, CancellationToken ct)
    {
        var assignment = await LoadOpenAsync(c.AssignmentId, ct);
        if (assignment.Status != AssignmentStatus.Assigned) throw new BusinessRuleException("Marking has started, so the books cannot be released. Cancel the assignment instead.");
        var books = await db.AnswerBookAllocations.Where(a => a.AssignmentId == assignment.Id).ToListAsync(ct);
        if (books.Count == 0) return 0;
        db.AnswerBookAllocations.RemoveRange(books);
        assignment.LastAllocatedAt = clock.GetUtcNow().UtcDateTime;
        Audit(assignment, AuditActions.AssignmentBooksReleased, $"Released {books.Count} answer books of", new { books.Count });
        await db.SaveChangesAsync(ct);
        return books.Count;
    }

    private async Task<ExaminerAssignment> LoadAsync(int id, CancellationToken ct)
    {
        var assignment = await db.ExaminerAssignments.Include(a => a.Examiner).Include(a => a.PaperVersion).ThenInclude(v => v.Paper).ThenInclude(p => p.Examination)
            .FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw new NotFoundException("Assignment");
        assignment.PaperVersion.Paper.Examination.EnsureNotFinished();
        return assignment;
    }

    private async Task<ExaminerAssignment> LoadOpenAsync(int id, CancellationToken ct)
    {
        var assignment = await LoadAsync(id, ct);
        return assignment.Status is AssignmentStatus.Assigned or AssignmentStatus.InProgress ? assignment
            : throw new BusinessRuleException("This assignment is closed.");
    }

    private void Audit(ExaminerAssignment a, string action, string what, object details) =>
        audit.Add(action, $"{what} {a.Examiner.Username} for {a.PaperVersion.Paper.Title}.", target: a.Examiner,
            entityType: nameof(ExaminerAssignment), entityId: a.Id.ToString(), details: details);
}
