using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Features.Approvals;
using GradeX.Application.Features.Users;
using GradeX.Application.Security;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Papers;

public sealed record PaperListItemDto(int Id, string ExaminationCode, string SubjectCode, string SubjectName, string PaperType, string Title,
    DateOnly? ExamDate, TimeOnly? StartTime, int DurationMinutes, decimal TotalMarks, int LatestVersion, DocumentStatus LatestStatus,
    bool HasApprovedVersion, bool HasApprovedKey, bool HasApprovedRubric);
public sealed record VersionSummaryDto(int Id, int VersionNumber, DocumentStatus Status, DateTime CreatedAt, string? CreatedByName,
    DateTime? SubmittedAt, string? SubmittedByName, DateTime? ApprovedAt, string? ApprovedByName);
/// <summary>IsLocked: a version has been submitted or approved, so the title and type no longer change.</summary>
public sealed record PaperDetailDto(int Id, int ExaminationId, string ExaminationCode, string ExaminationName, bool CanPlan, bool IsFinished,
    int SubjectId, string SubjectCode, string SubjectName, string PaperType, string Title, DateOnly? ExamDate, TimeOnly? StartTime, int DurationMinutes,
    bool IsLocked, IReadOnlyList<VersionSummaryDto> Versions, byte[] RowVersion);

public sealed record GetPapersQuery(string? Search = null, int? ExaminationId = null, int? SubjectId = null, DocumentStatus? Status = null,
    string SortBy = "examDate", bool Descending = false, int Page = 1, int PageSize = 10) : IRequest<PagedResult<PaperListItemDto>>, IPagedQuery;
public sealed record GetPaperQuery(int Id) : IRequest<PaperDetailDto>;

/// <summary>Creates a paper together with version 1 as a draft.</summary>
public sealed record CreatePaperCommand(int ExaminationId, int SubjectId, string Title, string PaperType, decimal TotalMarks, string? Instructions,
    DateOnly? ExamDate, TimeOnly? StartTime, int DurationMinutes) : IRequest<int>;
public sealed record UpdatePaperCommand(int Id, string Title, string PaperType, byte[] RowVersion) : IRequest;
/// <summary>The duration belongs to the paper version; it can change here only while no version is approved.</summary>
public sealed record SchedulePaperCommand(int Id, DateOnly? ExamDate, TimeOnly? StartTime, int DurationMinutes, byte[] RowVersion) : IRequest;

internal sealed class GetPapersValidator : AbstractValidator<GetPapersQuery>
{
    private static readonly string[] SortFields = ["examDate", "title", "subjectCode"];
    public GetPapersValidator()
    {
        this.AddPagingRules();
        RuleFor(q => q.Search).MaximumLength(100);
        RuleFor(q => q.Status).IsInEnum();
        RuleFor(q => q.SortBy).Must(s => SortFields.Contains(s)).WithMessage($"Sort by one of: {string.Join(", ", SortFields)}.");
    }
}
internal static class PaperFieldRules
{
    public static void PaperType<T>(this IRuleBuilder<T, string> rule) => rule.Code(30);
    public static void Duration<T>(this IRuleBuilder<T, int> rule) =>
        rule.InclusiveBetween(10, 600).WithMessage("The duration must be between 10 and 600 minutes.");
    public static void StartTime<T>(this IRuleBuilder<T, TimeOnly?> rule, Func<T, DateOnly?> date) =>
        rule.Must((c, time) => time is null || date(c) is not null).WithMessage("Give the date as well as the start time.");
}
internal sealed class CreatePaperValidator : AbstractValidator<CreatePaperCommand>
{
    public CreatePaperValidator()
    {
        RuleFor(c => c.Title).NotEmpty().MaximumLength(200);
        RuleFor(c => c.PaperType).PaperType();
        RuleFor(c => c.TotalMarks).Marks();
        RuleFor(c => c.Instructions).MaximumLength(4000);
        RuleFor(c => c.DurationMinutes).Duration();
        RuleFor(c => c.StartTime).StartTime(c => c.ExamDate);
    }
}
internal sealed class UpdatePaperValidator : AbstractValidator<UpdatePaperCommand>
{
    public UpdatePaperValidator() { RuleFor(c => c.Title).NotEmpty().MaximumLength(200); RuleFor(c => c.PaperType).PaperType(); }
}
internal sealed class SchedulePaperValidator : AbstractValidator<SchedulePaperCommand>
{
    public SchedulePaperValidator() { RuleFor(c => c.DurationMinutes).Duration(); RuleFor(c => c.StartTime).StartTime(c => c.ExamDate); }
}

internal sealed class PaperQueries(IApplicationDbContext db) :
    IRequestHandler<GetPapersQuery, PagedResult<PaperListItemDto>>, IRequestHandler<GetPaperQuery, PaperDetailDto>
{
    public Task<PagedResult<PaperListItemDto>> Handle(GetPapersQuery q, CancellationToken ct)
    {
        var papers = db.Papers.AsNoTracking();
        if (q.Search?.Trim() is { Length: > 0 } search)
            papers = papers.Where(p => p.Title.Contains(search) || p.Subject.Code.Contains(search) || p.Subject.Name.Contains(search));
        if (q.ExaminationId is { } examinationId) papers = papers.Where(p => p.ExaminationId == examinationId);
        if (q.SubjectId is { } subjectId) papers = papers.Where(p => p.SubjectId == subjectId);
        if (q.Status is { } status)
            papers = papers.Where(p => p.Versions.OrderByDescending(v => v.VersionNumber).Select(v => v.Status).First() == status);
        var ordered = (q.SortBy, q.Descending) switch
        {
            ("title", false) => papers.OrderBy(p => p.Title),
            ("title", true) => papers.OrderByDescending(p => p.Title),
            ("subjectCode", false) => papers.OrderBy(p => p.Subject.Code),
            ("subjectCode", true) => papers.OrderByDescending(p => p.Subject.Code),
            (_, true) => papers.OrderByDescending(p => p.ExamDate).ThenByDescending(p => p.StartTime),
            _ => papers.OrderBy(p => p.ExamDate == null).ThenBy(p => p.ExamDate).ThenBy(p => p.StartTime)
        };
        return ordered.ThenBy(p => p.Id).Select(p => new PaperListItemDto(
            p.Id, p.Examination.Code, p.Subject.Code, p.Subject.Name, p.PaperType, p.Title, p.ExamDate, p.StartTime, p.DurationMinutes,
            p.Versions.OrderByDescending(v => v.VersionNumber).Select(v => v.TotalMarks).First(),
            p.Versions.OrderByDescending(v => v.VersionNumber).Select(v => v.VersionNumber).First(),
            p.Versions.OrderByDescending(v => v.VersionNumber).Select(v => v.Status).First(),
            p.Versions.Any(v => v.Status == DocumentStatus.Approved),
            db.AnswerKeys.Any(k => k.PaperVersion.PaperId == p.Id && k.PaperVersion.Status == DocumentStatus.Approved && k.Status == DocumentStatus.Approved),
            db.MarkingRubrics.Any(r => r.PaperVersion.PaperId == p.Id && r.PaperVersion.Status == DocumentStatus.Approved && r.Status == DocumentStatus.Approved)))
            .ToPagedResultAsync(q, ct);
    }

    public async Task<PaperDetailDto> Handle(GetPaperQuery request, CancellationToken ct)
    {
        var p = await db.Papers.AsNoTracking().Include(x => x.Examination).Include(x => x.Subject).FirstOrDefaultAsync(x => x.Id == request.Id, ct)
            ?? throw new NotFoundException("Paper");
        var versions = await db.PaperVersions.Where(v => v.PaperId == p.Id).SelectSummaries(db).ToListAsync(ct);
        return new PaperDetailDto(p.Id, p.ExaminationId, p.Examination.Code, p.Examination.Name, p.Examination.IsPlanning, p.Examination.IsFinished,
            p.SubjectId, p.Subject.Code, p.Subject.Name, p.PaperType, p.Title, p.ExamDate, p.StartTime, p.DurationMinutes,
            versions.Any(v => v.Status != DocumentStatus.Draft), versions, p.RowVersion);
    }
}

public static class VersionSummaries
{
    /// <summary>Newest version first.</summary>
    public static IQueryable<VersionSummaryDto> SelectSummaries<T>(this IQueryable<T> versions, IApplicationDbContext db) where T : VersionedDocument =>
        versions.AsNoTracking().OrderByDescending(v => v.VersionNumber).Select(v => new VersionSummaryDto(v.Id, v.VersionNumber, v.Status, v.CreatedAt,
            db.Users.Where(u => u.Id == v.CreatedBy).Select(u => u.FullName).FirstOrDefault(), v.SubmittedAt,
            db.Users.Where(u => u.Id == v.SubmittedBy).Select(u => u.FullName).FirstOrDefault(), v.ApprovedAt,
            db.Users.Where(u => u.Id == v.ApprovedBy).Select(u => u.FullName).FirstOrDefault()));
}

internal sealed class PaperCommands(IApplicationDbContext db, AuditService audit, ApprovalWorkflow workflow) :
    IRequestHandler<CreatePaperCommand, int>, IRequestHandler<UpdatePaperCommand>, IRequestHandler<SchedulePaperCommand>
{
    public async Task<int> Handle(CreatePaperCommand c, CancellationToken ct)
    {
        var examination = await db.LoadExaminationAsync(c.ExaminationId, ct);
        examination.EnsurePlanning();
        var offered = await db.ExaminationSubjects.Where(s => s.ExaminationId == examination.Id && s.SubjectId == c.SubjectId)
            .Select(s => new { s.MaximumMarks }).FirstOrDefaultAsync(ct) ?? throw new BusinessRuleException("This subject is not part of the examination.");
        if (c.TotalMarks > offered.MaximumMarks)
            throw new BusinessRuleException($"The subject carries only {offered.MaximumMarks:0.##} marks in this examination.");
        var type = c.PaperType.Trim().ToUpperInvariant();
        await EnsureTypeFreeAsync(examination.Id, c.SubjectId, type, null, ct);

        var paper = new Paper
        {
            ExaminationId = examination.Id, SubjectId = c.SubjectId, Title = c.Title.Trim(), PaperType = type,
            ExamDate = c.ExamDate, StartTime = c.StartTime, DurationMinutes = c.DurationMinutes,
            Versions = [new PaperVersion { VersionNumber = 1, TotalMarks = c.TotalMarks, DurationMinutes = c.DurationMinutes, Instructions = c.Instructions.NullIfBlank() }]
        };
        await PaperSlots.EnsureFreeAsync(db, paper, examination, ct);
        workflow.Record(paper.Versions.First(), DocumentEventType.Created, "Created");
        db.Papers.Add(paper);
        await db.SaveNewAsync(audit, paper, AuditActions.PaperCreated, $"Created paper {paper.Title} ({type}) for {examination.Code}.", null, ct);
        return paper.Id;
    }

    public async Task Handle(UpdatePaperCommand c, CancellationToken ct)
    {
        var paper = await LoadAsync(c.Id, c.RowVersion, ct);
        if (await db.PaperVersions.AnyAsync(v => v.PaperId == paper.Id && v.Status != DocumentStatus.Draft, ct))
            throw new BusinessRuleException("A version of this paper has been submitted or approved, so its title and type are fixed.");
        var type = c.PaperType.Trim().ToUpperInvariant();
        await EnsureTypeFreeAsync(paper.ExaminationId, paper.SubjectId, type, paper.Id, ct);
        var before = new { paper.Title, paper.PaperType };
        (paper.Title, paper.PaperType) = (c.Title.Trim(), type);
        audit.AddFor(paper, AuditActions.PaperUpdated, $"Updated paper {paper.Title}.", new { before, after = new { paper.Title, paper.PaperType } });
        await db.SaveChangesAsync(ct);
    }

    public async Task Handle(SchedulePaperCommand c, CancellationToken ct)
    {
        var paper = await LoadAsync(c.Id, c.RowVersion, ct);
        var before = new { paper.ExamDate, paper.StartTime, paper.DurationMinutes };
        if (c.DurationMinutes != paper.DurationMinutes)
        {
            var versions = await db.PaperVersions.Where(v => v.PaperId == paper.Id).ToListAsync(ct);
            if (versions.Any(v => v.Status != DocumentStatus.Draft))
                throw new BusinessRuleException("The duration is part of the submitted or approved paper. Start a new version to change it.");
            foreach (var draft in versions) draft.DurationMinutes = c.DurationMinutes;
        }
        (paper.ExamDate, paper.StartTime, paper.DurationMinutes) = (c.ExamDate, c.StartTime, c.DurationMinutes);
        await PaperSlots.EnsureFreeAsync(db, paper, paper.Examination, ct);
        audit.AddFor(paper, AuditActions.PaperScheduled, $"Scheduled paper {paper.Title}.",
            new { before, after = new { paper.ExamDate, paper.StartTime, paper.DurationMinutes } });
        await db.SaveChangesAsync(ct);
    }

    private async Task<Paper> LoadAsync(int id, byte[] rowVersion, CancellationToken ct)
    {
        var paper = await db.Papers.Include(p => p.Examination).FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException("Paper");
        paper.EnsureUnchanged(rowVersion);
        paper.Examination.EnsurePlanning();
        return paper;
    }

    private async Task EnsureTypeFreeAsync(int examinationId, int subjectId, string type, int? exceptId, CancellationToken ct)
    {
        if (await db.Papers.AnyAsync(p => p.ExaminationId == examinationId && p.SubjectId == subjectId && p.PaperType == type && p.Id != exceptId, ct))
            throw new ConflictException($"This subject already has a paper {type} in this examination.");
    }

}

public static class PaperSlots
{
    /// <summary>Candidates of one technology cannot sit two papers at the same time.</summary>
    public static async Task EnsureFreeAsync(IApplicationDbContext db, Paper paper, Examination examination, CancellationToken ct)
    {
        if (paper.ExamDate is not { } date) return;
        if (date < examination.StartDate || date > examination.EndDate)
            throw new BusinessRuleException($"The date must be between {examination.StartDate:d MMM yyyy} and {examination.EndDate:d MMM yyyy}.");
        var technologies = db.ExaminationSubjects.Where(s => s.ExaminationId == examination.Id && s.SubjectId == paper.SubjectId).Select(s => s.TechnologyId);
        var sameDay = await db.Papers.AsNoTracking().Where(p => p.ExaminationId == examination.Id && p.Id != paper.Id && p.ExamDate == date
            && db.ExaminationSubjects.Any(s => s.ExaminationId == examination.Id && s.SubjectId == p.SubjectId && technologies.Contains(s.TechnologyId))).ToListAsync(ct);
        if (sameDay.FirstOrDefault(paper.OverlapsWith) is { } clash)
            throw new BusinessRuleException($"This overlaps with {clash.Title}, which some of the same candidates sit.");
    }
}
