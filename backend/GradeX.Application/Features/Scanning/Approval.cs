using System.Text.Json;
using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Features.Marking;
using GradeX.Application.Features.Users;
using GradeX.Application.Security;
using GradeX.Domain.Auditing;
using GradeX.Domain.Scanning;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Scanning;

public sealed record ChecklistItemDto(int Number, string Title, bool Passed, string Detail);
/// <summary>CanApprove: every item passed and the current user did not work on the book.</summary>
public sealed record ApprovalChecklistDto(int AnswerBookId, string Code, AnswerBookStatus Status, IReadOnlyList<ChecklistItemDto> Items, bool AllPassed,
    bool IsMaker, bool CanApprove, string? Blocker, bool EvaluationPackageReady, string? PackageProblem);
public sealed record ReadyBookDto(int Id, string Code, string BatchNumber, string? BarcodeSerial, string RollNumber, string CandidateName, string RegistrationNumber,
    string ExaminationCode, string SubjectCode, string SubjectName, string PaperType, int PaperVersionNumber, int PageCount, int WrittenPages, int BlankPages,
    AnswerBookStatus Status, DateTime? ApprovedAt, string? ApprovedBy, DateTime? ReadyAt);

public sealed record GetApprovalChecklistQuery(int Id) : IRequest<ApprovalChecklistDto>;
public sealed record GetApprovalQueueQuery(string? Search = null, int? BatchId = null, int Page = 1, int PageSize = 10)
    : IRequest<PagedResult<AnswerBookListItemDto>>, IPagedQuery;
public sealed record ApproveAnswerBookCommand(int Id, string? Comment, byte[] RowVersion) : IRequest<AnswerBookStatus>;
/// <summary>Rejected books are never evaluated; their barcode and candidate become free for the right book.</summary>
public sealed record RejectAnswerBookCommand(int Id, string Reason, byte[] RowVersion) : IRequest;
/// <summary>Sends a verified book back with a note of what to look at again.</summary>
public sealed record ReturnAnswerBookCommand(int Id, string Reason, byte[] RowVersion) : IRequest;
public sealed record GetReadyAnswerBooksQuery(string? Search = null, int? ExaminationId = null, int? PaperId = null, AnswerBookStatus? Status = null,
    int Page = 1, int PageSize = 10) : IRequest<PagedResult<ReadyBookDto>>, IPagedQuery;
/// <summary>Hands approved books over to evaluation once their paper has an approved answer key and rubric. Returns how many moved.</summary>
public sealed record HandOverApprovedBooksCommand(int? PaperId) : IRequest<int>;

internal sealed class GetApprovalQueueValidator : AbstractValidator<GetApprovalQueueQuery>
{
    public GetApprovalQueueValidator() { this.AddPagingRules(); RuleFor(q => q.Search).MaximumLength(100); }
}
internal sealed class GetReadyAnswerBooksValidator : AbstractValidator<GetReadyAnswerBooksQuery>
{
    public GetReadyAnswerBooksValidator()
    {
        this.AddPagingRules();
        RuleFor(q => q.Search).MaximumLength(100);
        RuleFor(q => q.Status).Must(s => s is null or AnswerBookStatus.Approved or AnswerBookStatus.ReadyForEvaluation).WithMessage("Choose Approved or Ready for AI evaluation.");
    }
}
internal sealed class ApproveAnswerBookValidator : AbstractValidator<ApproveAnswerBookCommand>
{
    public ApproveAnswerBookValidator() { RuleFor(c => c.Comment).MaximumLength(1000); RuleFor(c => c.RowVersion).NotEmpty(); }
}
internal sealed class RejectAnswerBookValidator : AbstractValidator<RejectAnswerBookCommand>
{
    public RejectAnswerBookValidator() { RuleFor(c => c.Reason).NotEmpty().MinimumLength(5).MaximumLength(1000); RuleFor(c => c.RowVersion).NotEmpty(); }
}
internal sealed class ReturnAnswerBookValidator : AbstractValidator<ReturnAnswerBookCommand>
{
    public ReturnAnswerBookValidator() { RuleFor(c => c.Reason).NotEmpty().MinimumLength(5).MaximumLength(500); RuleFor(c => c.RowVersion).NotEmpty(); }
}

/// <summary>
/// The twelve checks before approval, and who counts as having worked on a book. Separate approval is mandatory:
/// whoever scanned, corrected, classified or resolved anything on a book can never approve it.
/// </summary>
public sealed class ApprovalRules(IApplicationDbContext db)
{
    public async Task<HashSet<int>> MakersAsync(AnswerBook book, CancellationToken ct)
    {
        var id = book.Id;
        var makers = new HashSet<int>();
        makers.UnionWith(await db.ScannedFiles.Where(f => f.AnswerBookId == id && f.CreatedBy != null).Select(f => f.CreatedBy!.Value).ToListAsync(ct));
        // Whoever uploaded a pile a page was sorted out of. Putting a page in by hand asks for processing, which is counted below.
        makers.UnionWith(await db.ScannedFiles.Where(f => f.AnswerBookId == id && f.SourceFile != null && f.SourceFile.CreatedBy != null).Select(f => f.SourceFile!.CreatedBy!.Value).ToListAsync(ct));
        makers.UnionWith(await db.CoverFieldCorrections.Where(x => x.AnswerBookId == id && x.UserId != null).Select(x => x.UserId!.Value).ToListAsync(ct));
        makers.UnionWith(await db.AnswerBookBarcodes.Where(x => x.AnswerBookId == id && x.UserId != null).Select(x => x.UserId!.Value).ToListAsync(ct));
        makers.UnionWith(await db.PageClassifications.Where(x => x.AnswerBookId == id && x.UserId != null).Select(x => x.UserId!.Value).ToListAsync(ct));
        makers.UnionWith(await db.BookletExceptions.Where(x => x.AnswerBookId == id && x.ResolvedBy != null && x.Resolution != ExceptionResolution.Corrected).Select(x => x.ResolvedBy!.Value).ToListAsync(ct));
        makers.UnionWith(await db.ProcessingJobs.Where(x => x.AnswerBookId == id && x.RequestedBy != null).Select(x => x.RequestedBy!.Value).ToListAsync(ct));
        makers.UnionWith(await db.PageAnomalies.Where(x => x.AnswerBookId == id && x.ResolvedBy != null).Select(x => x.ResolvedBy!.Value).ToListAsync(ct));
        if (book.CreatedBy is { } uploader) makers.Add(uploader);
        makers.Add(book.Batch.OperatorId);
        return makers;
    }

    public async Task<List<ChecklistItemDto>> ChecklistAsync(AnswerBook book, CancellationToken ct)
    {
        var verification = await db.BookletVerificationRecords.AsNoTracking().Where(v => v.AnswerBookId == book.Id).OrderByDescending(v => v.Id).FirstOrDefaultAsync(ct);
        var files = book.Files.Where(f => f.Status != ScannedFileStatus.Removed).ToList();
        var open = book.Exceptions.Where(e => e.Status == ExceptionStatus.Open).ToList();
        var registration = book.RegistrationId is { } registrationId
            ? await db.ExamRegistrations.AsNoTracking().Where(r => r.Id == registrationId).Select(r => new { r.RollNumber, r.Candidate.FullName, r.Status }).FirstOrDefaultAsync(ct) : null;
        bool Passed(Func<BookletVerificationRecord, CheckResult> check) => verification is not null && check(verification) == CheckResult.Passed;
        var unsure = book.CoverFields.Where(f => BookletVerifier.RequiredFields.Contains(f.Field) && f.NeedsReview).Select(f => CoverFields.Label(f.Field)).ToList();
        var missing = BookletVerifier.RequiredFields.Where(f => book.CoverFields.All(x => x.Field != f)).Select(CoverFields.Label).ToList();
        return
        [
            new(1, "Original scan stored unchanged", files.Count > 0 && files.All(f => f.Status == ScannedFileStatus.Processed && f.Sha256.Length == 64),
                $"{files.Count} file(s) kept with their SHA-256 fingerprints."),
            new(2, "Barcode valid in the inventory", book.BarcodeValidation == BarcodeValidation.Valid && book.BarcodeInventoryId is not null,
                book.BarcodeValidation is { } v ? BookletVerifier.BarcodeMessage(v, book.BarcodeSerial) : "No barcode yet."),
            new(3, "Barcode used by this book only", Passed(r => r.BarcodeIntegrity), verification is null ? "Not checked yet." : $"Barcode integrity: {verification.BarcodeIntegrity}."),
            new(4, "Candidate found by roll number", registration is { Status: Domain.Academics.RegistrationStatus.Registered } && Passed(r => r.CandidateMatch),
                registration is null ? "No registration linked." : $"Roll number {registration.RollNumber}: {registration.FullName}."),
            new(5, "Candidate registered for this subject", book.RegistrationSubjectId is not null, book.RegistrationSubjectId is null ? "Not linked to a subject registration." : "Linked to the subject registration."),
            new(6, "Examination and date match", Passed(r => r.ExaminationMatch), verification is null ? "Not checked yet." : $"Examination match: {verification.ExaminationMatch}."),
            new(7, "Subject and code match", Passed(r => r.SubjectMatch), verification is null ? "Not checked yet." : $"Subject match: {verification.SubjectMatch}."),
            new(8, "Paper matches its approved version", Passed(r => r.PaperMatch) && book.PaperVersionId is not null,
                book.PaperVersionId is null ? "No approved paper version linked." : $"Paper match: {verification?.PaperMatch}."),
            new(9, "Cover data read reliably or confirmed", Passed(r => r.CoverDataQuality) && unsure.Count == 0 && missing.Count == 0,
                unsure.Concat(missing).ToList() is { Count: > 0 } list ? $"Needs review: {string.Join(", ", list)}." : "Every required field is reliable or confirmed."),
            new(10, "Every page accounted for", book.PageCount > 0 && book.UnaccountedPages == 0 && book.InventoryStatus != InventoryStatus.ConfirmedMissing,
                $"{book.PageCount} received, {book.WrittenPages} written, {book.BlankPages} blank, {book.UnaccountedPages} unaccounted. Inventory: {book.InventoryStatus}."),
            new(11, "No open exceptions", open.Count == 0, open.Count == 0 ? "None." : $"{open.Count} open, {open.Count(e => e.Severity == ExceptionSeverity.Critical)} critical."),
            new(12, "Latest checks passed", verification?.Outcome == CheckResult.Passed && book.Status == AnswerBookStatus.Verified,
                verification is null ? "Not checked yet." : $"Checked {verification.VerifiedAt:yyyy-MM-dd HH:mm} UTC: {verification.Outcome}.")
        ];
    }
}

internal sealed class BookletApprovalHandlers(IApplicationDbContext db, BookletVerifier verifier, ApprovalRules rules, ISender mediator, AuditService audit, Evaluation.EvaluationQueueing evaluation,
    ICurrentUser currentUser, TimeProvider clock) :
    IRequestHandler<GetApprovalChecklistQuery, ApprovalChecklistDto>, IRequestHandler<GetApprovalQueueQuery, PagedResult<AnswerBookListItemDto>>,
    IRequestHandler<ApproveAnswerBookCommand, AnswerBookStatus>, IRequestHandler<RejectAnswerBookCommand>, IRequestHandler<ReturnAnswerBookCommand>,
    IRequestHandler<GetReadyAnswerBooksQuery, PagedResult<ReadyBookDto>>, IRequestHandler<HandOverApprovedBooksCommand, int>
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<ApprovalChecklistDto> Handle(GetApprovalChecklistQuery q, CancellationToken ct)
    {
        var book = await verifier.LoadAsync(q.Id, ct);
        var items = await rules.ChecklistAsync(book, ct);
        var maker = (await rules.MakersAsync(book, ct)).Contains(currentUser.RequireUserId());
        var (ready, problem) = await PackageAsync(book.PaperId, ct);
        var all = items.All(i => i.Passed);
        var blocker = book.Status != AnswerBookStatus.Verified ? $"The book is {Describe(book.Status)}, not verified."
            : !all ? "Some checks have not passed." : maker ? "You worked on this answer book, so someone else must approve it." : null;
        return new ApprovalChecklistDto(book.Id, book.Code, book.Status, items, all, maker, blocker is null, blocker, ready, problem);
    }

    public Task<PagedResult<AnswerBookListItemDto>> Handle(GetApprovalQueueQuery q, CancellationToken ct) =>
        mediator.Send(new GetAnswerBooksQuery(q.Search, q.BatchId, null, AnswerBookStatus.Verified, q.Page, q.PageSize), ct);

    public async Task<AnswerBookStatus> Handle(ApproveAnswerBookCommand c, CancellationToken ct)
    {
        var book = await verifier.LoadAsync(c.Id, ct);
        book.EnsureUnchanged(c.RowVersion);
        var userId = currentUser.RequireUserId();
        if (book.Status != AnswerBookStatus.Verified) throw new BusinessRuleException($"Only a verified answer book can be approved. This one is {Describe(book.Status)}.");
        // Checked again now: something may have changed since the book was verified.
        await verifier.VerifyAsync(book, null, ct);
        var items = await rules.ChecklistAsync(book, ct);
        if (items.FirstOrDefault(i => !i.Passed) is { } failed) throw new BusinessRuleException($"Check {failed.Number} has not passed: {failed.Title}. {failed.Detail}");
        if ((await rules.MakersAsync(book, ct)).Contains(userId))
            throw new ForbiddenException("You worked on this answer book, so someone else must approve it.");

        (book.Status, book.ApprovedAt, book.ApprovedBy, book.StatusReason) = (AnswerBookStatus.Approved, Now, userId, "Approved. Waiting for the paper's approved answer key and rubric.");
        book.Approvals.Add(new BookletApprovalRecord
        {
            Decision = ApprovalDecision.Approved, Comment = c.Comment.NullIfBlank(), Checklist = JsonSerializer.Serialize(items, JsonSerializerOptions.Web), DecidedBy = userId, DecidedAt = Now
        });
        audit.AddFor(book, AuditActions.AnswerBookApproved, $"Approved answer book {book.Code} for evaluation.", new { comment = c.Comment.NullIfBlank() });
        await HandOverAsync(book, ct);
        await db.SaveChangesAsync(ct);
        evaluation.Notify();
        return book.Status;
    }

    public async Task Handle(RejectAnswerBookCommand c, CancellationToken ct)
    {
        var book = await verifier.LoadAsync(c.Id, ct);
        book.EnsureUnchanged(c.RowVersion);
        if (book.IsFinal) throw new BusinessRuleException("This answer book is already decided.");
        if (book.IsBusy) throw new BusinessRuleException("This answer book is being processed. Wait a moment.");
        var userId = currentUser.RequireUserId();
        var reason = c.Reason.Trim();
        (book.Status, book.RejectedAt, book.RejectedBy, book.StatusReason) = (AnswerBookStatus.Rejected, Now, userId, $"Rejected: {reason}"[..Math.Min(500, reason.Length + 10)]);
        // Rejection frees the barcode and the candidate's subject for the right book.
        (book.BarcodeInventoryId, book.RegistrationSubjectId) = (null, null);
        foreach (var open in book.Exceptions.Where(e => e.Status == ExceptionStatus.Open))
            (open.Status, open.Resolution, open.ResolvedAt, open.ResolvedBy, open.ResolutionNote) = (ExceptionStatus.Resolved, ExceptionResolution.Rejected, Now, userId, reason.Length > 500 ? reason[..500] : reason);
        book.Approvals.Add(new BookletApprovalRecord
        {
            Decision = ApprovalDecision.Rejected, Comment = reason, Checklist = JsonSerializer.Serialize(await rules.ChecklistAsync(book, ct), JsonSerializerOptions.Web),
            DecidedBy = userId, DecidedAt = Now
        });
        audit.AddFor(book, AuditActions.AnswerBookRejected, $"Rejected answer book {book.Code}.", new { reason });
        await db.SaveChangesAsync(ct);
    }

    public async Task Handle(ReturnAnswerBookCommand c, CancellationToken ct)
    {
        var book = await verifier.LoadAsync(c.Id, ct);
        book.EnsureUnchanged(c.RowVersion);
        if (book.Status != AnswerBookStatus.Verified) throw new BusinessRuleException("Only a verified answer book can be sent back.");
        var userId = currentUser.RequireUserId();
        var reason = c.Reason.Trim();
        book.Exceptions.Add(new BookletException
        {
            Type = ExceptionType.ReturnedByApprover, Severity = ExceptionSeverity.Warning, Status = ExceptionStatus.Open, Description = $"Sent back by the approver: {reason}", RaisedAt = Now
        });
        book.Approvals.Add(new BookletApprovalRecord
        {
            Decision = ApprovalDecision.Returned, Comment = reason, Checklist = JsonSerializer.Serialize(await rules.ChecklistAsync(book, ct), JsonSerializerOptions.Web),
            DecidedBy = userId, DecidedAt = Now
        });
        await verifier.VerifyAsync(book, null, ct);
        audit.AddFor(book, AuditActions.AnswerBookReturned, $"Sent answer book {book.Code} back for another look.", new { reason });
        await db.SaveChangesAsync(ct);
    }

    public Task<PagedResult<ReadyBookDto>> Handle(GetReadyAnswerBooksQuery q, CancellationToken ct)
    {
        var books = db.AnswerBooks.AsNoTracking().Where(b => b.Status == AnswerBookStatus.Approved || b.Status == AnswerBookStatus.ReadyForEvaluation);
        if (q.Status is { } status) books = books.Where(b => b.Status == status);
        if (q.ExaminationId is { } examinationId) books = books.Where(b => b.ExaminationId == examinationId);
        if (q.PaperId is { } paperId) books = books.Where(b => b.PaperId == paperId);
        if (q.Search?.Trim() is { Length: > 0 } search)
            books = books.Where(b => b.Code.Contains(search) || b.RollNumber!.Contains(search) || b.BarcodeSerial!.Contains(search) || b.Candidate!.FullName.Contains(search));
        return books.OrderByDescending(b => b.ReadyAt ?? b.ApprovedAt).ThenByDescending(b => b.Id).Select(b => new ReadyBookDto(b.Id, b.Code, b.Batch.BatchNumber, b.BarcodeSerial,
            b.RollNumber!, b.Candidate!.FullName, b.Candidate.RegistrationNumber, b.Batch.Examination.Code, b.Paper.Subject.Code, b.Paper.Subject.Name, b.Paper.PaperType,
            b.PaperVersion!.VersionNumber, b.PageCount, b.WrittenPages, b.BlankPages, b.Status, b.ApprovedAt,
            db.Users.Where(u => u.Id == b.ApprovedBy).Select(u => u.FullName).FirstOrDefault(), b.ReadyAt)).ToPagedResultAsync(q, ct);
    }

    public async Task<int> Handle(HandOverApprovedBooksCommand c, CancellationToken ct)
    {
        var ids = await db.AnswerBooks.Where(b => b.Status == AnswerBookStatus.Approved && (c.PaperId == null || b.PaperId == c.PaperId)).Select(b => b.Id).ToListAsync(ct);
        var moved = 0;
        foreach (var id in ids)
        {
            var book = await db.AnswerBooks.FirstAsync(b => b.Id == id, ct);
            if (await HandOverAsync(book, ct)) moved++;
        }
        await db.SaveChangesAsync(ct);
        evaluation.Notify();
        return moved;
    }

    /// <summary>Evaluation reads marking data only through the evaluation package, which exists only when everything is approved.</summary>
    private async Task<bool> HandOverAsync(AnswerBook book, CancellationToken ct)
    {
        var (ready, problem) = await PackageAsync(book.PaperId, ct);
        if (!ready)
        {
            book.StatusReason = $"Approved. Not yet handed to evaluation: {problem}";
            return false;
        }
        (book.Status, book.ReadyAt, book.StatusReason) = (AnswerBookStatus.ReadyForEvaluation, Now, "Ready for AI evaluation. AI marks are recommendations only; the examiner decides.");
        audit.AddFor(book, AuditActions.AnswerBookHandedOver, $"Handed answer book {book.Code} to evaluation.");
        evaluation.QueueOnHandOver(book);
        return true;
    }

    private async Task<(bool Ready, string? Problem)> PackageAsync(int paperId, CancellationToken ct)
    {
        try
        {
            await mediator.Send(new GetEvaluationPackageQuery(paperId), ct);
            return (true, null);
        }
        catch (BusinessRuleException ex) { return (false, ex.Message); }
    }

    private static string Describe(AnswerBookStatus status) => status switch
    {
        AnswerBookStatus.ReadyForEvaluation => "ready for evaluation",
        AnswerBookStatus.ManualReview => "waiting for manual review",
        AnswerBookStatus.Exception => "on hold with an exception",
        _ => System.Text.RegularExpressions.Regex.Replace(status.ToString(), "(?<!^)([A-Z])", " $1").ToLowerInvariant()
    };
}
