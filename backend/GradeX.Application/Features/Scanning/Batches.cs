using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Features.Users;
using GradeX.Application.Security;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using GradeX.Domain.Scanning;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Scanning;

public sealed record BatchListItemDto(int Id, string BatchNumber, int ExaminationId, string ExaminationCode, string Session, string SubjectCode, string SubjectName,
    string PaperType, DateOnly? ExamDate, string? Technology, string? Centre, DateOnly ScanDate, string Operator, BatchStatus Status,
    int Books, int Processing, int Pending, int Exceptions, int Verified, int Approved, DateTime CreatedAt);
public sealed record StatusCountDto(AnswerBookStatus Status, int Count);
public sealed record BatchDto(int Id, string BatchNumber, int ExaminationId, string ExaminationCode, string ExaminationName, string Session, int PaperId,
    string PaperTitle, string SubjectCode, string SubjectName, string PaperType, DateOnly? ExamDate, int? TechnologyId, string? Technology, string? Centre,
    DateOnly ScanDate, int OperatorId, string Operator, string? Description, BatchStatus Status, DateTime CreatedAt, DateTime? OpenedAt, DateTime? ClosedAt,
    int Files, IReadOnlyList<StatusCountDto> Books, int OpenExceptions, byte[] RowVersion);
public sealed record PaperOptionDto(int Id, string Title, string SubjectCode, string SubjectName, string PaperType, DateOnly? ExamDate, IReadOnlyList<OptionDto> Technologies);
public sealed record ScanExaminationOptionDto(int Id, string Code, string Name, string Session, IReadOnlyList<string> Centres, IReadOnlyList<PaperOptionDto> Papers);

public sealed record GetBatchesQuery(string? Search = null, int? ExaminationId = null, BatchStatus? Status = null, int Page = 1, int PageSize = 10)
    : IRequest<PagedResult<BatchListItemDto>>, IPagedQuery;
public sealed record GetBatchQuery(int Id) : IRequest<BatchDto>;
/// <summary>Active examinations and their papers with an approved version: the only ones that can be scanned.</summary>
public sealed record GetBatchOptionsQuery : IRequest<IReadOnlyList<ScanExaminationOptionDto>>;

public sealed record CreateBatchCommand(int ExaminationId, int PaperId, int? TechnologyId, string? Centre, DateOnly ScanDate, string? Description) : IRequest<int>;
public sealed record UpdateBatchCommand(int Id, int PaperId, int? TechnologyId, string? Centre, DateOnly ScanDate, string? Description, byte[] RowVersion) : IRequest;
/// <summary>Open: start or resume scanning. Close: no more uploads.</summary>
public sealed record SetBatchStatusCommand(int Id, BatchStatus Status) : IRequest;

internal sealed class GetBatchesValidator : AbstractValidator<GetBatchesQuery>
{
    public GetBatchesValidator() { this.AddPagingRules(); RuleFor(q => q.Search).MaximumLength(100); RuleFor(q => q.Status).IsInEnum(); }
}
internal sealed class CreateBatchValidator : AbstractValidator<CreateBatchCommand>
{
    public CreateBatchValidator()
    {
        RuleFor(c => c.Centre).MaximumLength(100);
        RuleFor(c => c.Description).MaximumLength(500);
        RuleFor(c => c.ScanDate).NotEmpty();
    }
}
internal sealed class UpdateBatchValidator : AbstractValidator<UpdateBatchCommand>
{
    public UpdateBatchValidator()
    {
        RuleFor(c => c.Centre).MaximumLength(100);
        RuleFor(c => c.Description).MaximumLength(500);
        RuleFor(c => c.ScanDate).NotEmpty();
        RuleFor(c => c.RowVersion).NotEmpty();
    }
}
internal sealed class SetBatchStatusValidator : AbstractValidator<SetBatchStatusCommand>
{
    public SetBatchStatusValidator() => RuleFor(c => c.Status).IsInEnum().NotEqual(BatchStatus.Draft).WithMessage("A batch cannot go back to draft.");
}

internal sealed class BatchQueries(IApplicationDbContext db) : IRequestHandler<GetBatchesQuery, PagedResult<BatchListItemDto>>, IRequestHandler<GetBatchQuery, BatchDto>,
    IRequestHandler<GetBatchOptionsQuery, IReadOnlyList<ScanExaminationOptionDto>>
{
    private static readonly AnswerBookStatus[] Pending =
    [
        AnswerBookStatus.BarcodeVerificationPending, AnswerBookStatus.BarcodeVerified, AnswerBookStatus.CoverVerificationPending,
        AnswerBookStatus.CandidateVerificationPending, AnswerBookStatus.PageVerificationPending, AnswerBookStatus.ManualReview
    ];

    public Task<PagedResult<BatchListItemDto>> Handle(GetBatchesQuery q, CancellationToken ct)
    {
        var batches = db.ScanningBatches.AsNoTracking();
        if (q.Search?.Trim() is { Length: > 0 } search)
            batches = batches.Where(b => b.BatchNumber.Contains(search) || b.Paper.Subject.Code.Contains(search) || b.Paper.Subject.Name.Contains(search)
                || b.Examination.Code.Contains(search) || (b.Centre != null && b.Centre.Contains(search)));
        if (q.ExaminationId is { } examinationId) batches = batches.Where(b => b.ExaminationId == examinationId);
        if (q.Status is { } status) batches = batches.Where(b => b.Status == status);
        return batches.OrderByDescending(b => b.Id).Select(b => new BatchListItemDto(b.Id, b.BatchNumber, b.ExaminationId, b.Examination.Code,
            b.Examination.AcademicSession.Name, b.Paper.Subject.Code, b.Paper.Subject.Name, b.Paper.PaperType, b.Paper.ExamDate, b.Technology!.Name, b.Centre,
            b.ScanDate, b.Operator.FullName, b.Status, b.AnswerBooks.Count,
            b.AnswerBooks.Count(x => x.Status == AnswerBookStatus.Uploaded || x.Status == AnswerBookStatus.Processing),
            b.AnswerBooks.Count(x => Pending.Contains(x.Status)), b.AnswerBooks.Count(x => x.Status == AnswerBookStatus.Exception),
            b.AnswerBooks.Count(x => x.Status == AnswerBookStatus.Verified),
            b.AnswerBooks.Count(x => x.Status == AnswerBookStatus.Approved || x.Status == AnswerBookStatus.ReadyForEvaluation), b.CreatedAt)).ToPagedResultAsync(q, ct);
    }

    public async Task<BatchDto> Handle(GetBatchQuery q, CancellationToken ct)
    {
        var b = await db.ScanningBatches.AsNoTracking().Include(x => x.Examination).ThenInclude(e => e.AcademicSession).Include(x => x.Paper).ThenInclude(p => p.Subject)
            .Include(x => x.Technology).Include(x => x.Operator).FirstOrDefaultAsync(x => x.Id == q.Id, ct) ?? throw new NotFoundException("Batch");
        var counts = await db.AnswerBooks.Where(x => x.BatchId == b.Id).GroupBy(x => x.Status).Select(g => new StatusCountDto(g.Key, g.Count())).ToListAsync(ct);
        var files = await db.ScannedFiles.CountAsync(f => f.BatchId == b.Id && f.Status != ScannedFileStatus.Removed, ct);
        var exceptions = await db.BookletExceptions.CountAsync(e => e.AnswerBook.BatchId == b.Id && e.Status == ExceptionStatus.Open, ct);
        return new BatchDto(b.Id, b.BatchNumber, b.ExaminationId, b.Examination.Code, b.Examination.Name, b.Examination.AcademicSession.Name, b.PaperId, b.Paper.Title,
            b.Paper.Subject.Code, b.Paper.Subject.Name, b.Paper.PaperType, b.Paper.ExamDate, b.TechnologyId, b.Technology?.Name, b.Centre, b.ScanDate, b.OperatorId,
            b.Operator.FullName, b.Description, b.Status, b.CreatedAt, b.OpenedAt, b.ClosedAt, files, [.. counts.OrderBy(c => c.Status)], exceptions, b.RowVersion);
    }

    public async Task<IReadOnlyList<ScanExaminationOptionDto>> Handle(GetBatchOptionsQuery q, CancellationToken ct)
    {
        var examinations = await db.Examinations.AsNoTracking().Where(e => e.IsActive && e.Status == ExaminationStatus.InProgress)
            .OrderByDescending(e => e.StartDate).Select(e => new { e.Id, e.Code, e.Name, Session = e.AcademicSession.Name, e.Centres }).ToListAsync(ct);
        var ids = examinations.Select(e => e.Id).ToList();
        var papers = await db.Papers.AsNoTracking().Where(p => ids.Contains(p.ExaminationId) && p.IsActive && p.Versions.Any(v => v.Status == DocumentStatus.Approved))
            .OrderBy(p => p.Subject.Code).ThenBy(p => p.PaperType)
            .Select(p => new { p.Id, p.ExaminationId, p.SubjectId, p.Title, p.Subject.Code, p.Subject.Name, p.PaperType, p.ExamDate }).ToListAsync(ct);
        var technologies = await db.ExaminationSubjects.AsNoTracking().Where(s => ids.Contains(s.ExaminationId))
            .Select(s => new { s.ExaminationId, s.SubjectId, s.TechnologyId, s.Technology.Name }).ToListAsync(ct);
        return [.. examinations.Select(e => new ScanExaminationOptionDto(e.Id, e.Code, e.Name, e.Session, e.Centres,
            [.. papers.Where(p => p.ExaminationId == e.Id).Select(p => new PaperOptionDto(p.Id, p.Title, p.Code, p.Name, p.PaperType, p.ExamDate,
                [.. technologies.Where(t => t.ExaminationId == e.Id && t.SubjectId == p.SubjectId).OrderBy(t => t.Name).Select(t => new OptionDto(t.TechnologyId, t.Name))]))]))];
    }
}

internal sealed class BatchCommands(IApplicationDbContext db, AuditService audit, ICurrentUser currentUser, TimeProvider clock) :
    IRequestHandler<CreateBatchCommand, int>, IRequestHandler<UpdateBatchCommand>, IRequestHandler<SetBatchStatusCommand>
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<int> Handle(CreateBatchCommand c, CancellationToken ct)
    {
        var examination = await db.Examinations.FirstOrDefaultAsync(e => e.Id == c.ExaminationId, ct) ?? throw new NotFoundException("Examination");
        if (examination.Status != ExaminationStatus.InProgress)
            throw new BusinessRuleException($"{examination.Code} is not active. Answer books can be scanned only for an active examination.");
        await CheckPaperAsync(c.ExaminationId, c.PaperId, c.TechnologyId, ct);
        var batch = new ScanningBatch
        {
            BatchNumber = $"NEW-{Guid.NewGuid():N}"[..30], ExaminationId = c.ExaminationId, PaperId = c.PaperId, TechnologyId = c.TechnologyId,
            Centre = Centre(examination, c.Centre), ScanDate = c.ScanDate, OperatorId = currentUser.RequireUserId(), Description = c.Description.NullIfBlank(), Status = BatchStatus.Draft
        };
        db.ScanningBatches.Add(batch);
        await db.InTransactionAsync(async () =>
        {
            await db.SaveChangesAsync(ct);
            batch.BatchNumber = $"BTH-{c.ScanDate.Year}-{batch.Id:00000}";
            audit.AddFor(batch, AuditActions.BatchCreated, $"Created scanning batch {batch.BatchNumber}.", new { c.ExaminationId, c.PaperId, c.TechnologyId, batch.Centre });
            await db.SaveChangesAsync(ct);
        }, ct);
        return batch.Id;
    }

    public async Task Handle(UpdateBatchCommand c, CancellationToken ct)
    {
        var batch = await db.ScanningBatches.Include(b => b.Examination).FirstOrDefaultAsync(b => b.Id == c.Id, ct) ?? throw new NotFoundException("Batch");
        batch.EnsureUnchanged(c.RowVersion);
        if (batch.Status != BatchStatus.Draft) throw new BusinessRuleException("Only a draft batch can be changed: its answer books already belong to this paper.");
        await CheckPaperAsync(batch.ExaminationId, c.PaperId, c.TechnologyId, ct);
        (batch.PaperId, batch.TechnologyId, batch.Centre, batch.ScanDate, batch.Description) = (c.PaperId, c.TechnologyId, Centre(batch.Examination, c.Centre), c.ScanDate, c.Description.NullIfBlank());
        audit.AddFor(batch, AuditActions.BatchUpdated, $"Changed scanning batch {batch.BatchNumber}.", new { c.PaperId, c.TechnologyId, batch.Centre });
        await db.SaveChangesAsync(ct);
    }

    public async Task Handle(SetBatchStatusCommand c, CancellationToken ct)
    {
        var batch = await db.ScanningBatches.Include(b => b.Examination).FirstOrDefaultAsync(b => b.Id == c.Id, ct) ?? throw new NotFoundException("Batch");
        if (batch.Status == c.Status) return;
        if (c.Status == BatchStatus.Open)
        {
            if (batch.Examination.Status != ExaminationStatus.InProgress) throw new BusinessRuleException($"{batch.Examination.Code} is no longer active.");
            var first = batch.OpenedAt is null;
            (batch.Status, batch.OpenedAt, batch.ClosedAt, batch.ClosedBy) = (BatchStatus.Open, batch.OpenedAt ?? Now, null, null);
            audit.AddFor(batch, AuditActions.BatchOpened, $"{(first ? "Opened" : "Resumed")} scanning batch {batch.BatchNumber}.");
        }
        else
        {
            if (batch.Status == BatchStatus.Draft) throw new BusinessRuleException("Open the batch before closing it.");
            if (await db.AnswerBooks.AnyAsync(b => b.BatchId == batch.Id && (b.Status == AnswerBookStatus.Uploaded || b.Status == AnswerBookStatus.Processing), ct))
                throw new BusinessRuleException("Some answer books are still being processed. Close the batch when they are done.");
            (batch.Status, batch.ClosedAt, batch.ClosedBy) = (BatchStatus.Closed, Now, currentUser.RequireUserId());
            audit.AddFor(batch, AuditActions.BatchClosed, $"Closed scanning batch {batch.BatchNumber}.");
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The paper must belong to the examination and have an approved version; a technology must take its subject.</summary>
    private async Task CheckPaperAsync(int examinationId, int paperId, int? technologyId, CancellationToken ct)
    {
        var paper = await db.Papers.AsNoTracking().Include(p => p.Subject).FirstOrDefaultAsync(p => p.Id == paperId && p.ExaminationId == examinationId, ct)
            ?? throw new BusinessRuleException("This paper is not part of the examination.");
        if (!await db.PaperVersions.AnyAsync(v => v.PaperId == paperId && v.Status == DocumentStatus.Approved, ct))
            throw new BusinessRuleException($"{paper.Title} has no approved version yet, so its answer books cannot be scanned.");
        if (technologyId is { } id && !await db.ExaminationSubjects.AnyAsync(s => s.ExaminationId == examinationId && s.SubjectId == paper.SubjectId && s.TechnologyId == id, ct))
            throw new BusinessRuleException($"That technology does not take {paper.Subject.Code} in this examination.");
    }

    private static string? Centre(Examination examination, string? centre)
    {
        var value = centre.NullIfBlank();
        if (value is null || examination.Centres.Count == 0) return value;
        return examination.Centres.FirstOrDefault(c => string.Equals(c, value, StringComparison.OrdinalIgnoreCase))
            ?? throw new BusinessRuleException($"{value} is not a centre of {examination.Code}.");
    }
}
