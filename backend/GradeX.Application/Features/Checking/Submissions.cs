using System.Security.Cryptography;
using System.Text;
using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Features.FrontPages;
using GradeX.Application.Features.Scanning;
using GradeX.Application.Features.Users;
using GradeX.Application.Security;
using GradeX.Domain.Auditing;
using GradeX.Domain.Checking;
using GradeX.Domain.FrontPages;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Checking;

// Steps 1 and 3 of the three-step checking flow (user decision, 2026-12-30). A confirmed front page opens one answer book, keyed by
// roll number and subject code; its inside pages are uploaded in order without barcodes, then sent to the AI with the questions of
// the subject's question paper. The front page, the roll number and the name never leave the server.

public sealed record SubmissionPageDto(int Id, int PageNumber, string FileName, int FilePage, DateTime UploadedAt);

public sealed record SubmissionPaperDto(int Id, string Number, CheckingPaperStatus Status, int Questions, decimal TotalMarks, int ToCheck);

public sealed record SubmissionDto(int Id, string Number, SubmissionStatus Status, string RollNumber, string SubjectCode, string? SubjectName, string? ExaminationName,
    string? PaperType, int FrontPageId, string FrontPageNumber, SubmissionPaperDto? QuestionPaper, IReadOnlyList<SubmissionPageDto> Pages, int Runs, string? AiEngine,
    string? AiError, DateTime? SentAt, DateTime? EvaluatedAt, decimal? FinalMarks, decimal? MaximumMarks, DateTime CreatedAt, string? CreatedBy, bool CanEdit, bool CanSend,
    string? SendBlocker, bool AiConfigured, byte[] RowVersion);

public sealed record SubmissionListItemDto(int Id, string Number, SubmissionStatus Status, string RollNumber, string SubjectCode, string? SubjectName, int Pages,
    decimal? FinalMarks, decimal? MaximumMarks, DateTime CreatedAt, string? CreatedBy);

public sealed record GetSubmissionsQuery(string? Search = null, SubmissionStatus? Status = null, int Page = 1, int PageSize = 10)
    : IRequest<PagedResult<SubmissionListItemDto>>, IPagedQuery;
public sealed record GetSubmissionQuery(int Id) : IRequest<SubmissionDto>;
public sealed record GetSubmissionByFrontPageQuery(int FrontPageId) : IRequest<SubmissionDto>;
public sealed record GetSubmissionPageImageQuery(int Id, int PageId, bool Thumbnail) : IRequest<StoredImageDto>;

/// <summary>Step 1: saves and locks the confirmed front page and opens its answer book, in one transaction.</summary>
public sealed record ConfirmWorkflowFrontPageCommand(int FrontPageId, IReadOnlyList<FrontPageFieldInput> Fields, bool SameRollAndSubjectAccepted, byte[] RowVersion)
    : IRequest<SubmissionDto>;
/// <summary>Opens an answer book for a front page that was saved earlier and has none open.</summary>
public sealed record StartSubmissionCommand(int FrontPageId) : IRequest<SubmissionDto>;

/// <summary>Step 3: adds inside pages (images, or the pages of a PDF) after the ones already there, in the order given.</summary>
public sealed record AddSubmissionPagesCommand(int Id, IReadOnlyList<UploadFileInput> Files) : IRequest<SubmissionDto>;
public sealed record ReorderSubmissionPagesCommand(int Id, IReadOnlyList<int> PageIds, byte[] RowVersion) : IRequest<SubmissionDto>;
public sealed record DeleteSubmissionPageCommand(int Id, int PageId, byte[] RowVersion) : IRequest<SubmissionDto>;
/// <summary>
/// Sends the inside pages and the questions to the AI. Only an answer book with pages and a confirmed question paper. Without an AI
/// key on the server it waits as Ready for AI checking, and is checked once the key is set up.
/// </summary>
public sealed record SendSubmissionCommand(int Id, byte[] RowVersion) : IRequest<SubmissionDto>;
public sealed record CancelSubmissionCommand(int Id, string? Reason, byte[] RowVersion) : IRequest;

internal sealed class GetSubmissionsValidator : AbstractValidator<GetSubmissionsQuery>
{
    public GetSubmissionsValidator() { this.AddPagingRules(); RuleFor(q => q.Search).MaximumLength(100); RuleFor(q => q.Status).IsInEnum(); }
}
internal sealed class ReorderSubmissionPagesValidator : AbstractValidator<ReorderSubmissionPagesCommand>
{
    public ReorderSubmissionPagesValidator()
    {
        RuleFor(c => c.PageIds).NotEmpty().Must(p => p is null || p.Distinct().Count() == p.Count).WithMessage("Each page can be listed once.");
        RuleFor(c => c.RowVersion).NotEmpty();
    }
}
internal sealed class CancelSubmissionValidator : AbstractValidator<CancelSubmissionCommand>
{
    public CancelSubmissionValidator() { RuleFor(c => c.Reason).NotEmpty().WithMessage("Say why the answer book is cancelled.").MaximumLength(500); RuleFor(c => c.RowVersion).NotEmpty(); }
}

/// <summary>Opens an answer book for a saved front page, inside the caller's transaction.</summary>
public static class CheckingStart
{
    public static async Task<StudentAnswerSubmission> CreateAsync(IApplicationDbContext db, AuditService audit, FrontPageScan scan,
        IReadOnlyDictionary<FrontPageField, string?> values, CancellationToken ct)
    {
        string? Get(FrontPageField f) => values.TryGetValue(f, out var v) ? v : null;
        var submission = new StudentAnswerSubmission
        {
            FrontPageScanId = scan.Id, RollNumber = Get(FrontPageField.RollNumber) ?? throw new BusinessRuleException("The front page has no roll number."),
            SubjectCode = CheckingRules.SubjectCode(Get(FrontPageField.SubjectCode) ?? throw new BusinessRuleException("The front page has no subject code.")),
            SubjectName = Cut(Get(FrontPageField.SubjectName), 150), ExaminationName = Cut(Get(FrontPageField.ExaminationName), 150), PaperType = Cut(Get(FrontPageField.PaperType), 5)
        };
        db.StudentAnswerSubmissions.Add(submission);
        await db.SaveChangesAsync(ct);
        submission.Number = $"SUB-{submission.CreatedAt:yyyy}-{submission.Id:D5}";
        audit.AddFor(submission, AuditActions.CheckingStarted, $"Opened answer book {submission.Number} for checking from front page {scan.Number}.",
            new { frontPage = scan.Number, submission.SubjectCode });
        await db.SaveChangesAsync(ct);
        return submission;
    }

    private static string? Cut(string? text, int length) => text is { } t && t.Length > length ? t[..length] : text;
}

internal sealed class SubmissionHandlers(IApplicationDbContext db, IDocumentStorage storage, IAnswerPageImages images, IAnswerEvaluator evaluator, ICheckingQueue queue,
    ISender mediator, AuditService audit, ICurrentUser currentUser, TimeProvider clock) :
    IRequestHandler<GetSubmissionsQuery, PagedResult<SubmissionListItemDto>>, IRequestHandler<GetSubmissionQuery, SubmissionDto>,
    IRequestHandler<GetSubmissionByFrontPageQuery, SubmissionDto>, IRequestHandler<GetSubmissionPageImageQuery, StoredImageDto>,
    IRequestHandler<ConfirmWorkflowFrontPageCommand, SubmissionDto>, IRequestHandler<StartSubmissionCommand, SubmissionDto>,
    IRequestHandler<AddSubmissionPagesCommand, SubmissionDto>, IRequestHandler<ReorderSubmissionPagesCommand, SubmissionDto>,
    IRequestHandler<DeleteSubmissionPageCommand, SubmissionDto>, IRequestHandler<SendSubmissionCommand, SubmissionDto>, IRequestHandler<CancelSubmissionCommand>
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private static readonly SubmissionStatus[] Editable = [SubmissionStatus.Draft, SubmissionStatus.AiFailed];
    /// <summary>While the server has no AI key nothing takes a waiting answer book, so it can still be changed or cancelled.</summary>
    private bool CanChange(SubmissionStatus status) => Editable.Contains(status) || status == SubmissionStatus.Queued && !evaluator.IsConfigured;

    public Task<PagedResult<SubmissionListItemDto>> Handle(GetSubmissionsQuery q, CancellationToken ct)
    {
        var list = db.StudentAnswerSubmissions.AsNoTracking();
        if (q.Status is { } status) list = list.Where(s => s.Status == status);
        if (q.Search?.Trim() is { Length: > 0 } search)
            list = list.Where(s => s.Number.Contains(search) || s.RollNumber.Contains(search) || s.SubjectCode.Contains(search));
        return list.OrderByDescending(s => s.Id).Select(s => new SubmissionListItemDto(s.Id, s.Number, s.Status, s.RollNumber, s.SubjectCode, s.SubjectName,
            s.Pages.Count, s.FinalMarks, s.MaximumMarks, s.CreatedAt, db.Users.Where(u => u.Id == s.CreatedBy).Select(u => u.FullName).FirstOrDefault())).ToPagedResultAsync(q, ct);
    }

    public Task<SubmissionDto> Handle(GetSubmissionQuery q, CancellationToken ct) => DetailAsync(q.Id, ct);

    public async Task<SubmissionDto> Handle(GetSubmissionByFrontPageQuery q, CancellationToken ct) =>
        await DetailAsync(await db.StudentAnswerSubmissions.Where(s => s.FrontPageScanId == q.FrontPageId && s.Status != SubmissionStatus.Cancelled)
            .Select(s => (int?)s.Id).FirstOrDefaultAsync(ct) ?? throw new NotFoundException("An open answer book for this front page"), ct);

    public async Task<StoredImageDto> Handle(GetSubmissionPageImageQuery q, CancellationToken ct)
    {
        var page = await db.SubmissionPages.AsNoTracking().Where(p => p.Id == q.PageId && p.SubmissionId == q.Id)
            .Select(p => new { p.StorageKey, p.ThumbnailKey, p.PageNumber }).FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Page");
        return new StoredImageDto(await storage.ReadAsync(q.Thumbnail ? page.ThumbnailKey : page.StorageKey, ct), "image/jpeg", $"page-{page.PageNumber}.jpg");
    }

    public async Task<SubmissionDto> Handle(ConfirmWorkflowFrontPageCommand c, CancellationToken ct)
    {
        await mediator.Send(new SaveFrontPageCommand(c.FrontPageId, c.Fields, c.SameRollAndSubjectAccepted, c.RowVersion, StartChecking: true), ct);
        return await Handle(new GetSubmissionByFrontPageQuery(c.FrontPageId), ct);
    }

    public async Task<SubmissionDto> Handle(StartSubmissionCommand c, CancellationToken ct)
    {
        var scan = await db.FrontPageScans.Include(s => s.Fields).FirstOrDefaultAsync(s => s.Id == c.FrontPageId, ct) ?? throw new NotFoundException("Front page");
        if (scan.Status != FrontPageStatus.Saved) throw new BusinessRuleException("Only a saved front page can open an answer book. Confirm it first.");
        if (scan.SubjectCode is null) throw new BusinessRuleException($"{scan.Number} was saved without a subject code, so it cannot be checked against a question paper.");
        if (await db.StudentAnswerSubmissions.AnyAsync(s => s.FrontPageScanId == scan.Id && s.Status != SubmissionStatus.Cancelled, ct))
            throw new ConflictException($"{scan.Number} already has an open answer book.");
        StudentAnswerSubmission? created = null;
        try
        {
            await db.InTransactionAsync(async () => created = await CheckingStart.CreateAsync(db, audit, scan, scan.Fields.ToDictionary(f => f.Field, f => f.Value), ct), ct);
        }
        catch (DbUpdateException ex) when (ex is not DbUpdateConcurrencyException)
        {
            throw new ConflictException($"{scan.Number} already has an open answer book.");
        }
        return await DetailAsync(created!.Id, ct);
    }

    public async Task<SubmissionDto> Handle(AddSubmissionPagesCommand c, CancellationToken ct)
    {
        var submission = await LoadEditableAsync(c.Id, null, ct);
        if (c.Files.Count == 0) throw new BusinessRuleException("Choose the answer pages to upload.");
        if (c.Files.Sum(f => (long)f.Content.Length) > CheckingRules.MaximumPagesBytes) throw new BusinessRuleException("Upload at most 100 MB at a time.");

        var sources = new List<(string Name, int FilePage, string Hash, ScanPageSource Source)>();
        foreach (var file in c.Files)
        {
            var name = ScanUploads.CleanName(file.FileName);
            if (file.Content.Length == 0) throw new BusinessRuleException($"{name} is empty.");
            DocumentInfo info;
            try { info = images.Inspect(file.Content); }
            catch (BusinessRuleException ex) { throw new BusinessRuleException($"{name}: {ex.Message}"); }
            var fileHash = SHA256.HashData(file.Content);
            for (var page = 1; page <= info.PageCount; page++)
                sources.Add((name, page, Convert.ToHexString(SHA256.HashData([.. fileHash, .. Encoding.ASCII.GetBytes($":{page}")])).ToLowerInvariant(),
                    new ScanPageSource(file.Content, info.ContentType, page)));
        }
        if (submission.Pages.Count + sources.Count > images.MaximumPages)
            throw new BusinessRuleException($"An answer book holds at most {images.MaximumPages} inside pages. It has {submission.Pages.Count}; this upload adds {sources.Count}.");
        var known = submission.Pages.Select(p => p.Sha256).ToHashSet();
        if (sources.FirstOrDefault(s => known.Contains(s.Hash)) is { Name: not null } again)
            throw new ConflictException($"Page {again.FilePage} of {again.Name} is already in this answer book.");
        if (sources.GroupBy(s => s.Hash).FirstOrDefault(g => g.Count() > 1) is { } twice)
            throw new ConflictException($"{twice.First().Name} was chosen twice.");

        var keys = new List<string>();
        try
        {
            var next = submission.Pages.Count == 0 ? 2 : submission.Pages.Max(p => p.PageNumber) + 1;
            foreach (var (name, filePage, hash, source) in sources)
            {
                PreparedPage prepared;
                try { prepared = images.Prepare(source); }
                catch (Exception ex) when (ex is not OperationCanceledException) { throw new BusinessRuleException($"Page {filePage} of {name} could not be opened. Scan it again."); }
                // The front page carries the roll number and name: it is never stored among the pages that go to the AI. A page
                // header with "Roll No" and "Subject" is accepted: it is painted over before the page is sent.
                if (!prepared.LooksLikeInsidePage)
                    throw new BusinessRuleException($"Page {filePage} of {name} looks like a front page, and no page header with \"Roll No\" and \"Subject\" was found on it to paint over. Upload only the inside answer pages (the front page was scanned in step 1), or scan this page again more clearly.");
                var key = await storage.SaveAsync(prepared.Jpeg, ct);
                keys.Add(key);
                var thumbnail = await storage.SaveAsync(prepared.Thumbnail, ct);
                keys.Add(thumbnail);
                submission.Pages.Add(new SubmissionPage
                {
                    PageNumber = next++, FileName = name, FilePage = filePage, StorageKey = key, ThumbnailKey = thumbnail, Sha256 = hash, UploadedAt = Now, UploadedBy = currentUser.RequireUserId()
                });
            }
            submission.UpdatedAt = Now;
            audit.AddFor(submission, AuditActions.CheckingPagesAdded, $"Added {sources.Count} answer page{(sources.Count == 1 ? "" : "s")} to {submission.Number}.",
                new { files = c.Files.Count, pages = sources.Count, total = submission.Pages.Count });
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            foreach (var key in keys) storage.Delete(key);
            throw;
        }
        return await DetailAsync(submission.Id, ct);
    }

    public async Task<SubmissionDto> Handle(ReorderSubmissionPagesCommand c, CancellationToken ct)
    {
        var submission = await LoadEditableAsync(c.Id, c.RowVersion, ct);
        if (!submission.Pages.Select(p => p.Id).Order().SequenceEqual(c.PageIds.Order()))
            throw new BusinessRuleException("List every page of the answer book once, in the new order.");
        var order = c.PageIds.Select((id, i) => (id, number: i + 2)).ToDictionary(x => x.id, x => x.number);
        await RenumberAsync(submission, order, ct, () =>
            audit.AddFor(submission, AuditActions.CheckingPagesChanged, $"Changed the order of the answer pages of {submission.Number}.", new { order = c.PageIds }));
        return await DetailAsync(submission.Id, ct);
    }

    public async Task<SubmissionDto> Handle(DeleteSubmissionPageCommand c, CancellationToken ct)
    {
        var submission = await LoadEditableAsync(c.Id, c.RowVersion, ct);
        var page = submission.Pages.FirstOrDefault(p => p.Id == c.PageId) ?? throw new NotFoundException("Page");
        var keys = new[] { page.StorageKey, page.ThumbnailKey };
        var order = submission.Pages.Where(p => p.Id != page.Id).OrderBy(p => p.PageNumber).Select((p, i) => (p.Id, number: i + 2)).ToDictionary(x => x.Id, x => x.number);
        db.SubmissionPages.Remove(page);
        await RenumberAsync(submission, order, ct, () =>
            audit.AddFor(submission, AuditActions.CheckingPagesChanged, $"Removed page {page.PageNumber} from {submission.Number}.", new { page = page.PageNumber, page.FileName, page.FilePage }));
        foreach (var key in keys) storage.Delete(key);
        return await DetailAsync(submission.Id, ct);
    }

    /// <summary>Page numbers are unique, and SQL Server checks that per statement, so pages pass through negative numbers first.</summary>
    private async Task RenumberAsync(StudentAnswerSubmission submission, Dictionary<int, int> order, CancellationToken ct, Action audited)
    {
        var pages = submission.Pages.Where(p => order.ContainsKey(p.Id)).ToList();
        await db.InTransactionAsync(async () =>
        {
            foreach (var p in pages) p.PageNumber = -order[p.Id];
            await db.SaveChangesAsync(ct);
            foreach (var p in pages) p.PageNumber = order[p.Id];
            submission.UpdatedAt = Now;
            audited();
            await db.SaveChangesAsync(ct);
        }, ct);
    }

    public async Task<SubmissionDto> Handle(SendSubmissionCommand c, CancellationToken ct)
    {
        var submission = await LoadEditableAsync(c.Id, c.RowVersion, ct);
        if (await SendBlockerAsync(submission.Pages.Count, submission.SubjectCode, submission.ExaminationName, ct) is { } blocker) throw new BusinessRuleException(blocker);
        var paper = await CheckingRules.OpenPapers(db, submission.SubjectCode, submission.ExaminationName).Where(p => p.Status == CheckingPaperStatus.Ready).FirstAsync(ct);
        (submission.QuestionPaperId, submission.Status, submission.SentAt, submission.SentBy, submission.AiError) =
            (paper.Id, SubmissionStatus.Queued, Now, currentUser.RequireUserId(), null);
        audit.AddFor(submission, AuditActions.CheckingSent, evaluator.IsConfigured
                ? $"Sent {submission.Number} to AI checking against question paper {paper.Number}."
                : $"{submission.Number} is ready for AI checking against question paper {paper.Number}. It waits until the AI is set up on the server.",
            new { pages = submission.Pages.Count, paper = paper.Number, withoutKey = true, aiConfigured = evaluator.IsConfigured });
        await db.SaveChangesAsync(ct);
        queue.Notify();
        return await DetailAsync(submission.Id, ct);
    }

    public async Task Handle(CancelSubmissionCommand c, CancellationToken ct)
    {
        var submission = await LoadEditableAsync(c.Id, c.RowVersion, ct);
        (submission.Status, submission.CancelledAt, submission.CancelledBy, submission.CancelReason) = (SubmissionStatus.Cancelled, Now, currentUser.RequireUserId(), c.Reason.NullIfBlank());
        audit.AddFor(submission, AuditActions.CheckingCancelled, $"Cancelled answer book {submission.Number}.", new { submission.CancelReason });
        await db.SaveChangesAsync(ct);
    }

    private async Task<string?> SendBlockerAsync(int pages, string subject, string? examination, CancellationToken ct)
    {
        if (pages == 0) return "Upload the inside answer pages first.";
        if (!await CheckingRules.OpenPapers(db, subject, examination).AnyAsync(p => p.Status == CheckingPaperStatus.Ready, ct))
            return $"Upload and confirm the question paper of {subject} first (step 2).";
        return null;
    }

    private async Task<StudentAnswerSubmission> LoadEditableAsync(int id, byte[]? rowVersion, CancellationToken ct)
    {
        var submission = await db.StudentAnswerSubmissions.Include(s => s.Pages).FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw new NotFoundException("Answer book");
        if (!CanChange(submission.Status))
            throw new BusinessRuleException(submission.Status switch
            {
                SubmissionStatus.Queued or SubmissionStatus.Evaluating => $"{submission.Number} is with the AI. Wait until it is marked.",
                SubmissionStatus.Cancelled => $"{submission.Number} was cancelled.",
                _ => $"{submission.Number} was sent to AI checking, so its pages can no longer be changed."
            });
        if (rowVersion is not null) submission.EnsureUnchanged(rowVersion);
        // A change to a waiting answer book takes it out of the queue: it is sent again when it is complete.
        if (submission.Status == SubmissionStatus.Queued)
            (submission.Status, submission.QuestionPaperId, submission.SentAt, submission.SentBy) = (SubmissionStatus.Draft, null, null, null);
        return submission;
    }

    private async Task<SubmissionDto> DetailAsync(int id, CancellationToken ct)
    {
        var s = await db.StudentAnswerSubmissions.AsNoTracking().Where(x => x.Id == id).Select(x => new
        {
            Submission = x, FrontPage = x.FrontPage.Number, CreatedBy = db.Users.Where(u => u.Id == x.CreatedBy).Select(u => u.FullName).FirstOrDefault()
        }).FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Answer book");
        var sub = s.Submission;
        var pages = await db.SubmissionPages.AsNoTracking().Where(p => p.SubmissionId == id).OrderBy(p => p.PageNumber)
            .Select(p => new SubmissionPageDto(p.Id, p.PageNumber, p.FileName, p.FilePage, p.UploadedAt)).ToListAsync(ct);
        var paperId = sub.QuestionPaperId ?? await CheckingRules.OpenPapers(db, sub.SubjectCode, sub.ExaminationName)
            .OrderByDescending(p => p.Status == CheckingPaperStatus.Ready).ThenByDescending(p => p.Id).Select(p => (int?)p.Id).FirstOrDefaultAsync(ct);
        SubmissionPaperDto? paper = null;
        if (paperId is { } pid)
        {
            var found = await db.CheckingQuestionPapers.AsNoTracking().Where(p => p.Id == pid).Select(p => new { p.Id, p.Number, p.Status }).FirstAsync(ct);
            var questions = await db.CheckingQuestions.AsNoTracking().Where(q => q.CheckingQuestionPaperId == pid)
                .Select(q => new { q.Part, q.PartAttemptCount, q.Marks, q.Confidence, q.Checked }).ToListAsync(ct);
            paper = new SubmissionPaperDto(found.Id, found.Number, found.Status, questions.Count,
                CheckingRules.Total(questions.Select(q => new MarkLine(q.Part, q.PartAttemptCount, q.Marks, q.Marks))).Maximum,
                found.Status == CheckingPaperStatus.Review ? questions.Count(q => q.Confidence < CheckingRules.Reliable && !q.Checked) : 0);
        }
        var canEdit = currentUser.Permissions.Contains(Permissions.CheckingUpload) && CanChange(sub.Status);
        var blocker = canEdit && sub.Status != SubmissionStatus.Queued ? await SendBlockerAsync(pages.Count, sub.SubjectCode, sub.ExaminationName, ct) : null;
        return new SubmissionDto(sub.Id, sub.Number, sub.Status, sub.RollNumber, sub.SubjectCode, sub.SubjectName, sub.ExaminationName, sub.PaperType, sub.FrontPageScanId,
            s.FrontPage, paper, pages, sub.Runs, sub.AiEngine, sub.AiError, sub.SentAt, sub.EvaluatedAt, sub.FinalMarks, sub.MaximumMarks, sub.CreatedAt, s.CreatedBy,
            canEdit, canEdit && sub.Status != SubmissionStatus.Queued && blocker is null, blocker, evaluator.IsConfigured, sub.RowVersion);
    }
}
