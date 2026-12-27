using System.Text;
using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Security;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using GradeX.Domain.Evaluation;
using GradeX.Domain.Results;
using GradeX.Domain.Scanning;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Results;

// ---- 5.1 Approved subject marks (read only) ----

/// <summary>One approved subject mark, traceable to its mark sheet and answer book.</summary>
public sealed record ApprovedSubjectMarkDto(int MarkSheetId, int AnswerBookId, string BookCode, int RegistrationId, string RollNumber, string RegistrationNumber,
    string Candidate, string Technology, int SubjectId, string SubjectCode, string SubjectName, string PaperType, decimal ObtainedMarks, decimal PaperMaximumMarks,
    decimal SubjectMaximumMarks, DateTime ApprovedAt, string? ApprovedBy);
public sealed record GetApprovedSubjectMarksQuery(int ExaminationId, int? TechnologyId = null, int? SubjectId = null, string? Search = null, int Page = 1, int PageSize = 10)
    : IRequest<PagedResult<ApprovedSubjectMarkDto>>, IPagedQuery;

/// <summary>How far each subject of an examination is: registered candidates, approved marks, books still being evaluated, and none scanned.</summary>
public sealed record SubjectProgressDto(int ExaminationSubjectId, string Technology, string SubjectCode, string SubjectName, decimal MaximumMarks,
    int Registered, int Approved, int Pending, int Missing);
public sealed record GetSubjectProgressQuery(int ExaminationId, int? TechnologyId = null) : IRequest<IReadOnlyList<SubjectProgressDto>>;

/// <summary>The subjects of one registration as they would be compiled now.</summary>
public sealed record GetRegistrationSubjectMarksQuery(int RegistrationId) : IRequest<CandidateResultDetailDto>;

// ---- 5.2 Compilation and 5.3 validation ----

public sealed record CheckSummaryDto(string Key, string Label, int Records, int Failed);
public sealed record ResultBatchListItemDto(int Id, string Number, int ExaminationId, string ExaminationCode, string ExaminationName, string? Technology,
    ResultBatchStatus Status, int Candidates, int Completed, bool? ValidationPassed, DateTime CompiledAt, string CompiledBy);
public sealed record ResultBatchDto(int Id, string Number, int ExaminationId, string ExaminationCode, string ExaminationName, string Session, int? TechnologyId,
    string? Technology, ResultBatchStatus Status, int Candidates, int Completed, int Pending, int Exceptions, decimal? TotalObtained, decimal TotalMaximum,
    bool? ValidationPassed, DateTime? ValidatedAt, string? ValidatedBy, IReadOnlyList<CheckSummaryDto> Checks, IReadOnlyDictionary<string, int> ExceptionsByCategory,
    DateTime CompiledAt, string CompiledBy, string? DiscardReason, string RuleNote, byte[] RowVersion);
public sealed record CandidateResultListItemDto(int Id, int RegistrationId, string RollNumber, string Candidate, string Technology, CandidateResultStatus Status,
    int Subjects, int ApprovedSubjects, decimal? ObtainedMarks, decimal MaximumMarks, decimal? Percentage);
public sealed record SubjectResultDto(int? Id, int ExaminationSubjectId, string SubjectCode, string SubjectName, SubjectResultStatus Status, decimal? ObtainedMarks,
    decimal? PaperMaximumMarks, decimal MaximumMarks, int? MarkSheetId, int? AnswerBookId, string? BookCode, DateTime? ApprovedAt, string? ApprovedBy, string? Note);
public sealed record CandidateResultDetailDto(int? Id, int RegistrationId, string RollNumber, string RegistrationNumber, string Candidate, string? FatherName,
    string Technology, CandidateResultStatus Status, decimal? ObtainedMarks, decimal MaximumMarks, decimal? Percentage, DateTime CompiledAt, IReadOnlyList<SubjectResultDto> Subjects);
public sealed record ResultExceptionDto(int Id, string Check, ResultExceptionCategory Category, int? CandidateResultId, string? RollNumber, string? SubjectCode, string Message);

public sealed record GetResultBatchesQuery(int? ExaminationId = null, ResultBatchStatus? Status = null, int Page = 1, int PageSize = 10) : IRequest<PagedResult<ResultBatchListItemDto>>, IPagedQuery;
public sealed record GetResultBatchQuery(int Id) : IRequest<ResultBatchDto>;
public sealed record GetBatchCandidatesQuery(int BatchId, string? Search = null, CandidateResultStatus? Status = null, int Page = 1, int PageSize = 10)
    : IRequest<PagedResult<CandidateResultListItemDto>>, IPagedQuery;
public sealed record GetCandidateResultQuery(int BatchId, int CandidateResultId) : IRequest<CandidateResultDetailDto>;
public sealed record GetBatchExceptionsQuery(int BatchId, ResultExceptionCategory? Category = null, string? Search = null, int Page = 1, int PageSize = 10)
    : IRequest<PagedResult<ResultExceptionDto>>, IPagedQuery;
public sealed record ExportBatchQuery(int BatchId) : IRequest<ExportedFileDto>;
public sealed record ExportedFileDto(byte[] Content, string FileName, string ContentType);

/// <summary>Compiles results for an examination, or one technology of it, from approved marks, then validates them.</summary>
public sealed record CompileResultsCommand(int ExaminationId, int? TechnologyId) : IRequest<int>;
/// <summary>Builds the given candidates again from the approved marks as they are now; all of them when none are given.</summary>
public sealed record RecompileResultsCommand(int BatchId, IReadOnlyList<int>? CandidateResultIds, byte[] RowVersion) : IRequest;
public sealed record ValidateResultsCommand(int BatchId) : IRequest;
public sealed record DiscardResultsCommand(int BatchId, string Reason, byte[] RowVersion) : IRequest;

internal sealed class ResultQueryValidators :
    AbstractValidator<GetApprovedSubjectMarksQuery>
{
    public ResultQueryValidators() { this.AddPagingRules(); RuleFor(q => q.Search).MaximumLength(50); }
}
internal sealed class GetResultBatchesValidator : AbstractValidator<GetResultBatchesQuery>
{
    public GetResultBatchesValidator() { this.AddPagingRules(); RuleFor(q => q.Status).IsInEnum(); }
}
internal sealed class GetBatchCandidatesValidator : AbstractValidator<GetBatchCandidatesQuery>
{
    public GetBatchCandidatesValidator() { this.AddPagingRules(); RuleFor(q => q.Search).MaximumLength(50); RuleFor(q => q.Status).IsInEnum(); }
}
internal sealed class GetBatchExceptionsValidator : AbstractValidator<GetBatchExceptionsQuery>
{
    public GetBatchExceptionsValidator() { this.AddPagingRules(); RuleFor(q => q.Search).MaximumLength(50); RuleFor(q => q.Category).IsInEnum(); }
}
internal sealed class RecompileResultsValidator : AbstractValidator<RecompileResultsCommand>
{
    public RecompileResultsValidator() { RuleFor(c => c.RowVersion).NotEmpty(); RuleFor(c => c.CandidateResultIds!.Count).LessThanOrEqualTo(1000).When(c => c.CandidateResultIds is not null); }
}
internal sealed class DiscardResultsValidator : AbstractValidator<DiscardResultsCommand>
{
    public DiscardResultsValidator()
    {
        RuleFor(c => c.Reason).NotEmpty().WithMessage("Say why the batch is discarded.").MaximumLength(1000);
        RuleFor(c => c.RowVersion).NotEmpty();
    }
}

internal sealed class ResultHandlers(IApplicationDbContext db, ResultCompiler compiler, AuditService audit, ICurrentUser currentUser, TimeProvider clock) :
    IRequestHandler<GetApprovedSubjectMarksQuery, PagedResult<ApprovedSubjectMarkDto>>, IRequestHandler<GetSubjectProgressQuery, IReadOnlyList<SubjectProgressDto>>,
    IRequestHandler<GetRegistrationSubjectMarksQuery, CandidateResultDetailDto>, IRequestHandler<GetResultBatchesQuery, PagedResult<ResultBatchListItemDto>>,
    IRequestHandler<GetResultBatchQuery, ResultBatchDto>, IRequestHandler<GetBatchCandidatesQuery, PagedResult<CandidateResultListItemDto>>,
    IRequestHandler<GetCandidateResultQuery, CandidateResultDetailDto>, IRequestHandler<GetBatchExceptionsQuery, PagedResult<ResultExceptionDto>>,
    IRequestHandler<ExportBatchQuery, ExportedFileDto>, IRequestHandler<CompileResultsCommand, int>, IRequestHandler<RecompileResultsCommand>,
    IRequestHandler<ValidateResultsCommand>, IRequestHandler<DiscardResultsCommand>
{
    /// <summary>Shown with every batch until the official rules are configured (stage 5.4).</summary>
    public const string RuleNote = "Provisional: marks and percentage only. Pass, fail and grades follow once the official PBTE result rules are configured.";

    public async Task<PagedResult<ApprovedSubjectMarkDto>> Handle(GetApprovedSubjectMarksQuery q, CancellationToken ct)
    {
        var sheets = db.MarkSheets.AsNoTracking().Where(s => s.Status == MarkSheetStatus.Submitted
            && s.AnswerBook.Registration!.ExaminationId == q.ExaminationId && s.AnswerBook.RegistrationSubjectId != null);
        if (q.TechnologyId is { } technology) sheets = sheets.Where(s => s.AnswerBook.Registration!.TechnologyId == technology);
        if (q.SubjectId is { } subject) sheets = sheets.Where(s => s.AnswerBook.Paper.SubjectId == subject);
        if (q.Search?.Trim() is { Length: > 0 } search)
            sheets = sheets.Where(s => s.AnswerBook.Registration!.RollNumber.Contains(search) || s.AnswerBook.Code.Contains(search) || s.AnswerBook.Registration.Candidate.FullName.Contains(search));
        return await sheets.OrderBy(s => s.AnswerBook.Registration!.RollNumber).ThenBy(s => s.AnswerBook.Paper.Subject.Code).Select(s => new ApprovedSubjectMarkDto(
            s.Id, s.AnswerBookId, s.AnswerBook.Code, s.AnswerBook.RegistrationId!.Value, s.AnswerBook.Registration!.RollNumber, s.AnswerBook.Registration.Candidate.RegistrationNumber,
            s.AnswerBook.Registration.Candidate.FullName, s.AnswerBook.Registration.Technology.Name, s.AnswerBook.Paper.SubjectId, s.AnswerBook.Paper.Subject.Code,
            s.AnswerBook.Paper.Subject.Name, s.AnswerBook.Paper.PaperType, s.TotalMarks!.Value, s.MaximumMarks, s.AnswerBook.RegistrationSubject!.ExaminationSubject.MaximumMarks,
            s.SubmittedAt!.Value, s.Decider!.FullName)).ToPagedResultAsync(q, ct);
    }

    public async Task<IReadOnlyList<SubjectProgressDto>> Handle(GetSubjectProgressQuery q, CancellationToken ct)
    {
        await ExaminationAsync(q.ExaminationId, ct);
        var subjects = db.RegistrationSubjects.Where(s => s.Registration.ExaminationId == q.ExaminationId && s.Registration.Status == RegistrationStatus.Registered
            && (q.TechnologyId == null || s.Registration.TechnologyId == q.TechnologyId));
        var rows = await subjects.Select(s => new
        {
            s.ExaminationSubjectId,
            Approved = db.MarkSheets.Any(m => m.Status == MarkSheetStatus.Submitted && m.AnswerBook.RegistrationSubjectId == s.Id),
            Scanned = db.AnswerBooks.Any(b => b.RegistrationSubjectId == s.Id && b.Status != AnswerBookStatus.Rejected)
        }).ToListAsync(ct);
        var names = await db.ExaminationSubjects.AsNoTracking().Where(es => es.ExaminationId == q.ExaminationId && (q.TechnologyId == null || es.TechnologyId == q.TechnologyId))
            .Select(es => new { es.Id, Technology = es.Technology.Name, es.Subject.Code, es.Subject.Name, es.MaximumMarks }).ToListAsync(ct);
        var byId = rows.ToLookup(r => r.ExaminationSubjectId);
        return [.. names.OrderBy(n => n.Technology).ThenBy(n => n.Code).Select(n => new SubjectProgressDto(n.Id, n.Technology, n.Code, n.Name, n.MaximumMarks,
            byId[n.Id].Count(), byId[n.Id].Count(r => r.Approved), byId[n.Id].Count(r => !r.Approved && r.Scanned), byId[n.Id].Count(r => !r.Approved && !r.Scanned)))];
    }

    public async Task<CandidateResultDetailDto> Handle(GetRegistrationSubjectMarksQuery q, CancellationToken ct)
    {
        var reg = await db.ExamRegistrations.AsNoTracking().FirstOrDefaultAsync(r => r.Id == q.RegistrationId, ct) ?? throw new NotFoundException("Registration");
        var result = (await compiler.BuildAsync(reg.ExaminationId, db.ExamRegistrations.Where(r => r.Id == reg.Id), ct)).Single();
        return await DetailAsync(result, ct);
    }

    public async Task<PagedResult<ResultBatchListItemDto>> Handle(GetResultBatchesQuery q, CancellationToken ct)
    {
        var batches = db.ResultBatches.AsNoTracking();
        if (q.ExaminationId is { } exam) batches = batches.Where(b => b.ExaminationId == exam);
        if (q.Status is { } status) batches = batches.Where(b => b.Status == status);
        return await batches.OrderByDescending(b => b.Id).Select(b => new ResultBatchListItemDto(b.Id, b.Number, b.ExaminationId, b.Examination.Code, b.Examination.Name,
            b.Technology!.Name, b.Status, b.Candidates, b.Completed, b.ValidationPassed, b.CompiledAt, b.Compiler.FullName)).ToPagedResultAsync(q, ct);
    }

    public async Task<ResultBatchDto> Handle(GetResultBatchQuery q, CancellationToken ct)
    {
        var b = await db.ResultBatches.AsNoTracking().Include(x => x.Examination).ThenInclude(e => e.AcademicSession).Include(x => x.Technology).Include(x => x.Compiler)
            .FirstOrDefaultAsync(x => x.Id == q.Id, ct) ?? throw new NotFoundException("Result batch");
        var counts = await db.CandidateResults.Where(r => r.BatchId == b.Id).GroupBy(r => r.Status).Select(g => new { g.Key, Count = g.Count(), Obtained = g.Sum(r => r.ObtainedMarks), Maximum = g.Sum(r => r.MaximumMarks) }).ToListAsync(ct);
        var run = await LatestRunAsync(b.Id, ct);
        var byCategory = run is null ? [] : await db.ResultValidationExceptions.Where(x => x.RunId == run.Id).GroupBy(x => x.Category)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key.ToString(), g => g.Count, ct);
        var validatedBy = run is null ? null : await db.Users.Where(u => u.Id == run.RunBy).Select(u => u.FullName).FirstOrDefaultAsync(ct);
        int Count(CandidateResultStatus s) => counts.FirstOrDefault(c => c.Key == s)?.Count ?? 0;
        var complete = counts.FirstOrDefault(c => c.Key == CandidateResultStatus.Complete);
        return new ResultBatchDto(b.Id, b.Number, b.ExaminationId, b.Examination.Code, b.Examination.Name, b.Examination.AcademicSession.Name, b.TechnologyId, b.Technology?.Name,
            b.Status, b.Candidates, Count(CandidateResultStatus.Complete), Count(CandidateResultStatus.Pending), Count(CandidateResultStatus.Exception),
            complete?.Obtained, counts.Sum(c => c.Maximum), b.ValidationPassed, b.ValidatedAt, validatedBy,
            [.. ResultCompiler.ChecksOf(run).Select(c => new CheckSummaryDto(c.Key, c.Label, c.Records, c.Failed))], byCategory,
            b.CompiledAt, b.Compiler.FullName, b.DiscardReason, RuleNote, b.RowVersion);
    }

    public async Task<PagedResult<CandidateResultListItemDto>> Handle(GetBatchCandidatesQuery q, CancellationToken ct)
    {
        await BatchAsync(q.BatchId, ct);
        var rows = db.CandidateResults.AsNoTracking().Where(r => r.BatchId == q.BatchId);
        if (q.Status is { } status) rows = rows.Where(r => r.Status == status);
        if (q.Search?.Trim() is { Length: > 0 } search) rows = rows.Where(r => r.Registration.RollNumber.Contains(search) || r.Registration.Candidate.FullName.Contains(search));
        return await rows.OrderBy(r => r.Registration.RollNumber).Select(r => new CandidateResultListItemDto(r.Id, r.RegistrationId, r.Registration.RollNumber,
            r.Registration.Candidate.FullName, r.Registration.Technology.Name, r.Status, r.Subjects.Count, r.Subjects.Count(s => s.Status == SubjectResultStatus.Approved),
            r.ObtainedMarks, r.MaximumMarks, r.Percentage)).ToPagedResultAsync(q, ct);
    }

    public async Task<CandidateResultDetailDto> Handle(GetCandidateResultQuery q, CancellationToken ct)
    {
        var result = await db.CandidateResults.AsNoTracking().Include(r => r.Subjects).FirstOrDefaultAsync(r => r.Id == q.CandidateResultId && r.BatchId == q.BatchId, ct)
            ?? throw new NotFoundException("Candidate result");
        return await DetailAsync(result, ct);
    }

    private async Task<CandidateResultDetailDto> DetailAsync(CandidateResult result, CancellationToken ct)
    {
        var reg = await db.ExamRegistrations.AsNoTracking().Where(r => r.Id == result.RegistrationId).Select(r => new
        {
            r.RollNumber, r.Candidate.RegistrationNumber, r.Candidate.FullName, r.Candidate.FatherName, Technology = r.Technology.Name
        }).FirstAsync(ct);
        var esIds = result.Subjects.Select(s => s.ExaminationSubjectId).ToList();
        var subjects = await db.ExaminationSubjects.AsNoTracking().Where(es => esIds.Contains(es.Id))
            .Select(es => new { es.Id, es.Subject.Code, es.Subject.Name }).ToDictionaryAsync(es => es.Id, ct);
        var bookIds = result.Subjects.Where(s => s.AnswerBookId != null).Select(s => s.AnswerBookId!.Value).ToList();
        var books = await db.AnswerBooks.AsNoTracking().Where(b => bookIds.Contains(b.Id)).Select(b => new { b.Id, b.Code }).ToDictionaryAsync(b => b.Id, b => b.Code, ct);
        var approverIds = result.Subjects.Where(s => s.ApprovedBy != null).Select(s => s.ApprovedBy!.Value).ToList();
        var approvers = await db.Users.AsNoTracking().Where(u => approverIds.Contains(u.Id)).Select(u => new { u.Id, u.FullName }).ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
        return new CandidateResultDetailDto(result.Id == 0 ? null : result.Id, result.RegistrationId, reg.RollNumber, reg.RegistrationNumber, reg.FullName, reg.FatherName, reg.Technology,
            result.Status, result.ObtainedMarks, result.MaximumMarks, result.Percentage, result.CompiledAt,
            [.. result.Subjects.OrderBy(s => subjects[s.ExaminationSubjectId].Code).Select(s => new SubjectResultDto(s.Id == 0 ? null : s.Id, s.ExaminationSubjectId,
                subjects[s.ExaminationSubjectId].Code, subjects[s.ExaminationSubjectId].Name, s.Status, s.ObtainedMarks, s.PaperMaximumMarks, s.MaximumMarks, s.MarkSheetId,
                s.AnswerBookId, s.AnswerBookId is { } b ? books.GetValueOrDefault(b) : null, s.ApprovedAt, s.ApprovedBy is { } a ? approvers.GetValueOrDefault(a) : null, s.Note))]);
    }

    public async Task<PagedResult<ResultExceptionDto>> Handle(GetBatchExceptionsQuery q, CancellationToken ct)
    {
        await BatchAsync(q.BatchId, ct);
        var run = await LatestRunAsync(q.BatchId, ct);
        if (run is null) return new PagedResult<ResultExceptionDto>([], q.Page, q.PageSize, 0);
        var rows = db.ResultValidationExceptions.AsNoTracking().Where(x => x.RunId == run.Id);
        if (q.Category is { } category) rows = rows.Where(x => x.Category == category);
        if (q.Search?.Trim() is { Length: > 0 } search) rows = rows.Where(x => x.RollNumber!.Contains(search) || x.SubjectCode!.Contains(search));
        return await rows.OrderBy(x => x.RollNumber).ThenBy(x => x.Id)
            .Select(x => new ResultExceptionDto(x.Id, x.Check, x.Category, x.CandidateResultId, x.RollNumber, x.SubjectCode, x.Message)).ToPagedResultAsync(q, ct);
    }

    public async Task<ExportedFileDto> Handle(ExportBatchQuery q, CancellationToken ct)
    {
        var batch = await BatchAsync(q.BatchId, ct);
        var rows = await db.CandidateResults.AsNoTracking().Where(r => r.BatchId == batch.Id).OrderBy(r => r.Registration.RollNumber).Select(r => new
        {
            r.Registration.RollNumber, r.Registration.Candidate.RegistrationNumber, r.Registration.Candidate.FullName, Technology = r.Registration.Technology.Name,
            r.Status, r.ObtainedMarks, r.MaximumMarks, r.Percentage,
            Subjects = r.Subjects.OrderBy(s => s.ExaminationSubject.Subject.Code).Select(s => new { s.ExaminationSubject.Subject.Code, s.ObtainedMarks, s.MaximumMarks, s.Status }).ToList()
        }).ToListAsync(ct);
        var csv = new StringBuilder();
        csv.AppendLine(Csv($"PROVISIONAL RESULTS, NOT OFFICIAL: batch {batch.Number}. {RuleNote}"));
        csv.AppendLine("Roll number,Registration number,Candidate,Technology,Status,Obtained,Maximum,Percentage,Subjects");
        foreach (var r in rows)
            csv.AppendLine(string.Join(",", Csv(r.RollNumber), Csv(r.RegistrationNumber), Csv(r.FullName), Csv(r.Technology), r.Status, r.ObtainedMarks?.ToString("0.##"),
                r.MaximumMarks.ToString("0.##"), r.Percentage?.ToString("0.00"),
                Csv(string.Join("; ", r.Subjects.Select(s => $"{s.Code} {(s.ObtainedMarks is { } m ? m.ToString("0.##") : "-")}/{s.MaximumMarks:0.##} {s.Status}")))));
        audit.Add(AuditActions.ResultsExported, $"Exported the provisional results of batch {batch.Number}.", entityType: nameof(ResultBatch), entityId: batch.Id.ToString(),
            details: new { rows = rows.Count });
        await db.SaveChangesAsync(ct);
        return new ExportedFileDto(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray(), $"{batch.Number}-provisional.csv", "text/csv");
    }

    /// <summary>Quotes a value and keeps spreadsheets from reading it as a formula.</summary>
    private static string Csv(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        if (value[0] is '=' or '+' or '-' or '@') value = "'" + value;
        return $"\"{value.Replace("\"", "\"\"")}\"";
    }

    public async Task<int> Handle(CompileResultsCommand c, CancellationToken ct)
    {
        var exam = await ExaminationAsync(c.ExaminationId, ct);
        if (exam.Status is not (ExaminationStatus.InProgress or ExaminationStatus.Completed))
            throw new BusinessRuleException("Results are compiled once the examination is active or completed.");
        if (c.TechnologyId is { } t && !await db.ExaminationSubjects.AnyAsync(es => es.ExaminationId == exam.Id && es.TechnologyId == t, ct))
            throw new BusinessRuleException("This technology is not part of the examination.");
        var open = await db.ResultBatches.Where(b => b.ExaminationId == exam.Id && b.Status == ResultBatchStatus.Draft
            && (c.TechnologyId == null || b.TechnologyId == null || b.TechnologyId == c.TechnologyId)).Select(b => b.Number).FirstOrDefaultAsync(ct);
        if (open is not null) throw new ConflictException($"Batch {open} already covers these candidates. Recompile it, or discard it first.");

        var results = await compiler.BuildAsync(exam.Id, compiler.InScope(exam.Id, c.TechnologyId), ct);
        if (results.Count == 0) throw new BusinessRuleException("No candidate is registered for this examination" + (c.TechnologyId is null ? "." : " in this technology."));
        var me = currentUser.RequireUserId();
        var now = clock.GetUtcNow().UtcDateTime;
        var batch = new ResultBatch
        {
            ExaminationId = exam.Id, TechnologyId = c.TechnologyId, Status = ResultBatchStatus.Draft, CompiledAt = now, CompiledBy = me,
            Candidates = results.Count, Completed = results.Count(r => r.Status == CandidateResultStatus.Complete), Results = results
        };
        await db.InTransactionAsync(async () =>
        {
            db.ResultBatches.Add(batch);
            await db.SaveChangesAsync(ct);
            batch.Number = $"RES-{now.Year}-{batch.Id:00000}";
            await db.SaveChangesAsync(ct);
            var run = await compiler.ValidateAsync(batch, me, ct);
            audit.Add(AuditActions.ResultsCompiled, $"Compiled results batch {batch.Number} for {exam.Code}: {batch.Completed} of {batch.Candidates} candidates complete.",
                entityType: nameof(ResultBatch), entityId: batch.Id.ToString(), details: new { exam = exam.Id, technology = c.TechnologyId, batch.Candidates, batch.Completed, validation = run.Passed });
            await db.SaveChangesAsync(ct);
        }, ct);
        return batch.Id;
    }

    public async Task Handle(RecompileResultsCommand c, CancellationToken ct)
    {
        var batch = await DraftAsync(c.BatchId, c.RowVersion, ct);
        var me = currentUser.RequireUserId();
        await db.InTransactionAsync(async () =>
        {
            var old = await db.CandidateResults.Where(r => r.BatchId == batch.Id && (c.CandidateResultIds == null || c.CandidateResultIds.Contains(r.Id))).ToListAsync(ct);
            if (c.CandidateResultIds is { } ids && old.Count != ids.Distinct().Count()) throw new NotFoundException("Candidate result");
            var scope = compiler.InScope(batch.ExaminationId, batch.TechnologyId);
            var regIds = old.Select(r => r.RegistrationId).ToList();
            // A whole recompile also picks up candidates registered since; a partial one only the chosen candidates.
            var fresh = await compiler.BuildAsync(batch.ExaminationId, c.CandidateResultIds is null ? scope : scope.Where(r => regIds.Contains(r.Id)), ct);
            db.CandidateResults.RemoveRange(old);
            await db.SaveChangesAsync(ct);
            foreach (var r in fresh) { r.BatchId = batch.Id; db.CandidateResults.Add(r); }
            batch.CompiledAt = clock.GetUtcNow().UtcDateTime;
            batch.CompiledBy = me;
            await db.SaveChangesAsync(ct);
            (batch.Candidates, batch.Completed) = (await db.CandidateResults.CountAsync(r => r.BatchId == batch.Id, ct),
                await db.CandidateResults.CountAsync(r => r.BatchId == batch.Id && r.Status == CandidateResultStatus.Complete, ct));
            var run = await compiler.ValidateAsync(batch, me, ct);
            audit.Add(AuditActions.ResultsRecompiled, $"Recompiled {(c.CandidateResultIds is null ? "all candidates" : $"{old.Count} candidate(s)")} of results batch {batch.Number}.",
                entityType: nameof(ResultBatch), entityId: batch.Id.ToString(), details: new { removed = old.Count, built = fresh.Count, validation = run.Passed });
            await db.SaveChangesAsync(ct);
        }, ct);
    }

    public async Task Handle(ValidateResultsCommand c, CancellationToken ct)
    {
        var batch = await db.ResultBatches.FirstOrDefaultAsync(b => b.Id == c.BatchId, ct) ?? throw new NotFoundException("Result batch");
        if (batch.Status != ResultBatchStatus.Draft) throw new BusinessRuleException("Only a draft batch is validated.");
        var run = await compiler.ValidateAsync(batch, currentUser.RequireUserId(), ct);
        audit.Add(AuditActions.ResultsValidated, $"Validated results batch {batch.Number}: {(run.Passed ? "all checks passed" : $"{run.Exceptions.Count} exception(s)")}.",
            entityType: nameof(ResultBatch), entityId: batch.Id.ToString(), details: new { passed = run.Passed, exceptions = run.Exceptions.Count });
        await db.SaveChangesAsync(ct);
    }

    public async Task Handle(DiscardResultsCommand c, CancellationToken ct)
    {
        var batch = await DraftAsync(c.BatchId, c.RowVersion, ct);
        (batch.Status, batch.DiscardReason) = (ResultBatchStatus.Discarded, c.Reason.Trim());
        audit.Add(AuditActions.ResultsDiscarded, $"Discarded results batch {batch.Number}: {batch.DiscardReason}", entityType: nameof(ResultBatch), entityId: batch.Id.ToString());
        await db.SaveChangesAsync(ct);
    }

    private async Task<Examination> ExaminationAsync(int id, CancellationToken ct) =>
        await db.Examinations.FirstOrDefaultAsync(e => e.Id == id, ct) ?? throw new NotFoundException("Examination");

    private async Task<ResultBatch> BatchAsync(int id, CancellationToken ct) =>
        await db.ResultBatches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id, ct) ?? throw new NotFoundException("Result batch");

    private async Task<ResultBatch> DraftAsync(int id, byte[] rowVersion, CancellationToken ct)
    {
        var batch = await db.ResultBatches.FirstOrDefaultAsync(b => b.Id == id, ct) ?? throw new NotFoundException("Result batch");
        if (!batch.RowVersion.SequenceEqual(rowVersion)) throw new ConflictException("This batch was changed by someone else. Reload it.");
        if (batch.Status != ResultBatchStatus.Draft) throw new BusinessRuleException("Only a draft batch can be changed.");
        return batch;
    }

    private Task<ResultValidationRun?> LatestRunAsync(int batchId, CancellationToken ct) =>
        db.ResultValidationRuns.AsNoTracking().Where(r => r.BatchId == batchId).OrderByDescending(r => r.Id).FirstOrDefaultAsync(ct);
}
