using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Security;
using GradeX.Domain.Auditing;
using GradeX.Domain.Identity;
using GradeX.Domain.Scanning;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Scanning;

/// <summary>How a person can settle the exception. Accept is offered only where accepting is allowed.</summary>
public sealed record ExceptionDto(int Id, int AnswerBookId, string AnswerBookCode, int BatchId, string BatchNumber, ExceptionType Type, ExceptionSeverity Severity,
    ExceptionStatus Status, CoverField? Field, int? PageId, int? PageSequence, string Description, string? Expected, string? Found, DateTime RaisedAt,
    DateTime? ResolvedAt, string? ResolvedBy, ExceptionResolution? Resolution, string? ResolutionNote, bool CanAccept, string Remedy);
public sealed record ExceptionTypeCountDto(ExceptionType Type, ExceptionSeverity Severity, int Count);
public sealed record ExceptionSummaryDto(int Open, int Critical, int Warnings, int BooksOnHold, IReadOnlyList<ExceptionTypeCountDto> ByType);

public sealed record GetExceptionsQuery(string? Search = null, ExceptionType? Type = null, ExceptionSeverity? Severity = null, ExceptionStatus? Status = ExceptionStatus.Open,
    int? BatchId = null, int? AnswerBookId = null, int Page = 1, int PageSize = 10) : IRequest<PagedResult<ExceptionDto>>, IPagedQuery;
public sealed record GetExceptionQuery(int Id) : IRequest<ExceptionDto>;
public sealed record GetExceptionSummaryQuery(int? BatchId = null) : IRequest<ExceptionSummaryDto>;
/// <summary>Accepts the finding as it stands, with a reason. Critical findings need the Resolve critical exceptions permission.</summary>
public sealed record AcceptExceptionCommand(int Id, string Reason) : IRequest;

internal sealed class GetExceptionsValidator : AbstractValidator<GetExceptionsQuery>
{
    public GetExceptionsValidator()
    {
        this.AddPagingRules();
        RuleFor(q => q.Search).MaximumLength(100);
        RuleFor(q => q.Type).IsInEnum();
        RuleFor(q => q.Severity).IsInEnum();
        RuleFor(q => q.Status).IsInEnum();
    }
}
internal sealed class AcceptExceptionValidator : AbstractValidator<AcceptExceptionCommand>
{
    public AcceptExceptionValidator() => RuleFor(c => c.Reason).NotEmpty().MinimumLength(5).MaximumLength(500);
}

public static class ExceptionRemedies
{
    /// <summary>What to do about an exception, in plain words.</summary>
    public static string For(ExceptionType type) => type switch
    {
        ExceptionType.ProcessingFailed => "Process the book again, or scan it again.",
        ExceptionType.BarcodeUnreadable => "Type the serial number printed on the book.",
        ExceptionType.BarcodeNotInInventory => "Check the serial number on the book and type it again, or ask an Exam Admin to add it to the inventory if PBTE issued it.",
        ExceptionType.BarcodeOtherExamination => "The book belongs to another examination: reject it here and scan it in the right batch.",
        ExceptionType.BarcodeVoided => "The serial number was voided. Check the book; reject it if it should not be evaluated.",
        ExceptionType.BarcodeAlreadyUsed or ExceptionType.BarcodeDuplicateInBatch => "Compare the two books. If this one is a second scan of the same book, reject it.",
        ExceptionType.RollNumberUnreadable or ExceptionType.LowConfidence or ExceptionType.MissingCoverField => "Compare with the cover and correct or confirm the value.",
        ExceptionType.RollNumberNotFound => "Check the roll number on the cover and correct it. If it is right, the candidate must be registered first.",
        ExceptionType.RegistrationCancelled => "The registration is cancelled. Reject the book or ask an Exam Admin about the registration.",
        ExceptionType.NotRegisteredForSubject => "Check the roll number. If it is right, the candidate is not registered for this subject: refer to an Exam Admin.",
        ExceptionType.DuplicateCandidateBook => "Two books carry the same candidate and paper. Check both and reject the wrong one.",
        ExceptionType.PageOrder => "Look at the page order. Accept it if the cover is simply scanned later, or scan the book again.",
        ExceptionType.IncompleteBooklet => "Count the sheets of the physical book and record what you find.",
        ExceptionType.DuplicatePage or ExceptionType.DamagedPage or ExceptionType.UnreadablePage or ExceptionType.RotatedPage or ExceptionType.UncertainPage =>
            "Open the page and settle what it is. Scan the book again if the page cannot be read.",
        ExceptionType.PageFromOtherBook => "This page's barcode belongs to another answer book. Take the page out and scan the right booklet again; accept it only if PBTE replaced the sheet.",
        ExceptionType.PageBarcodeUnreadable => "Compare the number printed on this page with the cover. Accept it if they match, or scan the book again.",
        ExceptionType.ReturnedByApprover => "Do what the approver asked, then accept this with a note of what was done.",
        _ => "Compare with the physical book. Correct the cover if it was read wrongly, or accept with a reason if the book is right."
    };
}

internal sealed class ExceptionHandlers(IApplicationDbContext db, BookletVerifier verifier, AuditService audit, ICurrentUser currentUser, TimeProvider clock) :
    IRequestHandler<GetExceptionsQuery, PagedResult<ExceptionDto>>, IRequestHandler<GetExceptionQuery, ExceptionDto>,
    IRequestHandler<GetExceptionSummaryQuery, ExceptionSummaryDto>, IRequestHandler<AcceptExceptionCommand>
{
    public Task<PagedResult<ExceptionDto>> Handle(GetExceptionsQuery q, CancellationToken ct)
    {
        var items = db.BookletExceptions.AsNoTracking();
        if (q.Search?.Trim() is { Length: > 0 } search)
            items = items.Where(e => e.AnswerBook.Code.Contains(search) || e.Description.Contains(search) || (e.AnswerBook.BarcodeSerial != null && e.AnswerBook.BarcodeSerial.Contains(search))
                || (e.AnswerBook.RollNumber != null && e.AnswerBook.RollNumber.Contains(search)));
        if (q.Type is { } type) items = items.Where(e => e.Type == type);
        if (q.Severity is { } severity) items = items.Where(e => e.Severity == severity);
        if (q.Status is { } status) items = items.Where(e => e.Status == status);
        if (q.BatchId is { } batchId) items = items.Where(e => e.AnswerBook.BatchId == batchId);
        if (q.AnswerBookId is { } bookId) items = items.Where(e => e.AnswerBookId == bookId);
        return Project(items.OrderByDescending(e => e.Severity == ExceptionSeverity.Critical).ThenByDescending(e => e.Id)).ToPagedResultAsync(q, ct);
    }

    public async Task<ExceptionDto> Handle(GetExceptionQuery q, CancellationToken ct) =>
        await Project(db.BookletExceptions.AsNoTracking().Where(e => e.Id == q.Id)).FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Exception");

    private IQueryable<ExceptionDto> Project(IQueryable<BookletException> items) => items.Select(e => new ExceptionDto(e.Id, e.AnswerBookId, e.AnswerBook.Code,
        e.AnswerBook.BatchId, e.AnswerBook.Batch.BatchNumber, e.Type, e.Severity, e.Status, e.Field, e.PageId,
        db.AnswerBookPages.Where(p => p.Id == e.PageId).Select(p => (int?)p.ScanSequence).FirstOrDefault(), e.Description, e.Expected, e.Found, e.RaisedAt, e.ResolvedAt,
        db.Users.Where(u => u.Id == e.ResolvedBy).Select(u => u.FullName).FirstOrDefault(), e.Resolution, e.ResolutionNote,
        e.Status == ExceptionStatus.Open && (BookletVerifier.Acceptable.Contains(e.Type) || e.Type == ExceptionType.ReturnedByApprover), ExceptionRemedies.For(e.Type)));

    public async Task<ExceptionSummaryDto> Handle(GetExceptionSummaryQuery q, CancellationToken ct)
    {
        var open = db.BookletExceptions.AsNoTracking().Where(e => e.Status == ExceptionStatus.Open && e.AnswerBook.Status != AnswerBookStatus.Rejected);
        if (q.BatchId is { } batchId) open = open.Where(e => e.AnswerBook.BatchId == batchId);
        var byType = await open.GroupBy(e => new { e.Type, e.Severity }).Select(g => new ExceptionTypeCountDto(g.Key.Type, g.Key.Severity, g.Count())).ToListAsync(ct);
        var hold = await open.Where(e => e.Severity == ExceptionSeverity.Critical).Select(e => e.AnswerBookId).Distinct().CountAsync(ct);
        return new ExceptionSummaryDto(byType.Sum(t => t.Count), byType.Where(t => t.Severity == ExceptionSeverity.Critical).Sum(t => t.Count),
            byType.Where(t => t.Severity == ExceptionSeverity.Warning).Sum(t => t.Count), hold, [.. byType.OrderByDescending(t => t.Severity).ThenByDescending(t => t.Count)]);
    }

    public async Task Handle(AcceptExceptionCommand c, CancellationToken ct)
    {
        var bookId = await db.BookletExceptions.Where(e => e.Id == c.Id).Select(e => (int?)e.AnswerBookId).FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Exception");
        var book = await verifier.LoadAsync(bookId, ct);
        var exception = book.Exceptions.First(e => e.Id == c.Id);
        if (exception.Status != ExceptionStatus.Open) throw new BusinessRuleException("This exception is already settled.");
        if (book.IsBusy || book.IsFinal) throw new BusinessRuleException("This answer book cannot be changed now.");
        if (!BookletVerifier.Acceptable.Contains(exception.Type) && exception.Type != ExceptionType.ReturnedByApprover)
            throw new BusinessRuleException($"This cannot simply be accepted. {ExceptionRemedies.For(exception.Type)}");
        // Silent correction of a critical mismatch is never allowed: it needs the higher permission and a reason.
        if (exception.Severity == ExceptionSeverity.Critical && !currentUser.Permissions.Contains(Permissions.AnswerBooksResolveCritical))
            throw new ForbiddenException("Only someone allowed to resolve critical exceptions can accept this.");
        var userId = currentUser.RequireUserId();
        var now = clock.GetUtcNow().UtcDateTime;
        (exception.Status, exception.Resolution, exception.ResolvedAt, exception.ResolvedBy, exception.ResolutionNote) =
            (ExceptionStatus.Resolved, ExceptionResolution.Accepted, now, userId, c.Reason.Trim());
        await verifier.VerifyAsync(book, userId, ct);
        audit.AddFor(book, AuditActions.AnswerBookExceptionResolved, $"Accepted \"{exception.Description}\" on answer book {book.Code}.",
            new { exception = exception.Id, type = exception.Type.ToString(), severity = exception.Severity.ToString(), exception.Expected, exception.Found, reason = c.Reason.Trim() });
        await db.SaveChangesAsync(ct);
    }
}
