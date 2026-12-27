using System.Text.Json;
using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Features.Marking;
using GradeX.Application.Features.Scanning;
using GradeX.Application.Features.Users;
using GradeX.Application.Security;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using GradeX.Domain.Evaluation;
using GradeX.Domain.Scanning;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Evaluation;

// Physical Examination Control (user decisions, 2026-12-22 and 2026-12-26): after AI marking and the automated checks, an
// Exam Admin checks each question and may change a mark with a reason. A Super Admin then approves the book (the marks are
// final and locked) or rejects it with a reason (it goes back for correction or a new evaluation). Nobody approves or
// rejects a book they scanned, corrected, checked answers on, sent to the AI, or gave or checked marks on, not even a Super
// Admin. Reviewers see the book code, never the candidate.

/// <summary>
/// A book as Physical Examination Control sees it: by its code, never by candidate, roll number or barcode. CanReview:
/// the signed-in user may check its marks now; Blocker says why not. CanApprove: they may approve or reject it.
/// </summary>
public sealed record MarkingBookDto(int AnswerBookId, string Code, string SubjectCode, string SubjectName, string PaperType, int WrittenPages,
    EvaluationStage Stage, int NeedsReview, int Questions, int Marked, string? Reviewer, decimal? TotalMarks, decimal MaximumMarks, DateTime? DecidedAt,
    bool CanReview, string? Blocker, bool CanApprove);

public sealed record RecommendationDto(int Id, bool IsAnswered, IReadOnlyList<int> Pages, string? Transcript, decimal RecommendedMarks, decimal ReadingConfidence,
    decimal MappingConfidence, decimal MarkingConfidence, IReadOnlyList<CriterionResultDto> Criteria, string? Reasoning, string? Feedback, bool NeedsReview, string? ReviewReason);
/// <summary>The final mark of one question, given by Physical Examination Control.</summary>
public sealed record ExaminerMarkDto(decimal Marks, string? Reason, string? Feedback, bool? Counts, DateTime MarkedAt);
public sealed record MarkingQuestionDto(int Id, string Part, string Number, string Text, AnswerType AnswerType, decimal MaximumMarks, string AttemptRule,
    AnswerDto? Answer, RubricRuleDto? Rule, RecommendationDto? Recommendation, ExaminerMarkDto? Mark);
public sealed record MarkingPageDto(int Number, bool IsCover, bool ReadByAi, PageClassification Classification);
public sealed record UnmatchedDto(int Page, string Transcript, string Note);
/// <summary>
/// RecommendedTotal and CurrentTotal follow the attempt rules: where more questions were answered than asked for, the
/// highest marks count. CanMark: the signed-in user may check and change the marks now; otherwise Blocker says why.
/// CanApprove: they may approve or reject the book; otherwise ApprovalBlocker says why. Problems: what the automated checks
/// found, and who accepted them. Reviewer: who started the check; DecidedBy: who approved it.
/// </summary>
public sealed record MarkingDto(int AnswerBookId, string Code, string SubjectCode, string SubjectName, string PaperType, MarkSheetStatus? Status, bool CanMark,
    string? Blocker, bool CanApprove, string? ApprovalBlocker, EvaluationStage Stage, string? Notice, decimal? RecommendedTotal, decimal CurrentTotal, decimal MaximumMarks,
    string? Comment, DateTime? SubmittedAt, string? Reviewer, string? DecidedBy, IReadOnlyList<string> Problems, string? ChecksAcceptedBy, string? ChecksNote, RejectionDto? LastRejection,
    string? RubricInstructions, IReadOnlyList<MarkingQuestionDto> Questions, IReadOnlyList<MarkingPageDto> Pages, IReadOnlyList<UnmatchedDto> Unmatched);

/// <summary>ToCheck: waiting for Physical Examination Control or being checked. Null: all of these and the decided ones.</summary>
public enum ControlFilter { ToCheck, Approved, Returned }

public sealed record GetMarkingBooksQuery(string? Search = null, ControlFilter? Filter = null, int Page = 1, int PageSize = 10) : IRequest<PagedResult<MarkingBookDto>>, IPagedQuery;
public sealed record GetMarkingQuery(int AnswerBookId) : IRequest<MarkingDto>;
/// <summary>A page for the reviewer, with the barcode covered. Of the cover only the writing lines are shown.</summary>
public sealed record GetMarkingPageQuery(int AnswerBookId, int Number) : IRequest<StoredImageDto>;
/// <summary>Confirms or changes the mark of one question. A mark that differs from the recommendation needs a reason.</summary>
/// Anyone who may check marks may do so, the people who worked on the book included; they can then never approve it.
public sealed record SaveMarkCommand(int AnswerBookId, int QuestionId, decimal Marks, string? Reason, string? Feedback, int? RecommendationId) : IRequest;
/// <summary>Approves the marks once every question has one. They are then final and locked. Super Admin only.</summary>
public sealed record ApproveMarksCommand(int AnswerBookId, string? Comment) : IRequest<decimal>;
/// <summary>Sends the book back for correction or a new evaluation. The reason is kept with the rejected check.</summary>
public sealed record RejectMarksCommand(int AnswerBookId, string Reason) : IRequest;
/// <summary>Lets a book whose automated checks found problems go on to Physical Examination Control. Needs a reason.</summary>
public sealed record AcceptChecksCommand(int AnswerBookId, string Reason) : IRequest;

internal sealed class GetMarkingBooksValidator : AbstractValidator<GetMarkingBooksQuery>
{
    public GetMarkingBooksValidator() { this.AddPagingRules(); RuleFor(q => q.Search).MaximumLength(30); RuleFor(q => q.Filter).IsInEnum(); }
}
internal sealed class SaveMarkValidator : AbstractValidator<SaveMarkCommand>
{
    public SaveMarkValidator()
    {
        RuleFor(c => c.Marks).GreaterThanOrEqualTo(0);
        RuleFor(c => c.Marks).PrecisionScale(6, 2, true).WithMessage("Use at most two decimal places.");
        RuleFor(c => c.Reason).MaximumLength(1000);
        RuleFor(c => c.Feedback).MaximumLength(2000);
    }
}
internal sealed class ApproveMarksValidator : AbstractValidator<ApproveMarksCommand>
{
    public ApproveMarksValidator() => RuleFor(c => c.Comment).MaximumLength(1000);
}
internal sealed class RejectMarksValidator : AbstractValidator<RejectMarksCommand>
{
    public RejectMarksValidator() => RuleFor(c => c.Reason).NotEmpty().WithMessage("Say why the book goes back.").MaximumLength(1000);
}
internal sealed class AcceptChecksValidator : AbstractValidator<AcceptChecksCommand>
{
    public AcceptChecksValidator() => RuleFor(c => c.Reason).NotEmpty().WithMessage("Say why the book can go on despite these problems.").MaximumLength(1000);
}

/// <summary>Loads what Physical Examination Control needs, and decides who may check a book.</summary>
public sealed class MarkingRules(IApplicationDbContext db, ICurrentUser currentUser, ISender mediator, MarkingSupport support, ApprovalRules approval)
{
    /// <summary>A handed-over book. Any other is reported as not existing.</summary>
    public async Task<AnswerBook> LoadAsync(int answerBookId, CancellationToken ct) =>
        await db.AnswerBooks.Include(b => b.Paper).ThenInclude(p => p.Subject).Include(b => b.Paper.Examination).Include(b => b.Batch)
            .FirstOrDefaultAsync(b => b.Id == answerBookId && b.Status == AnswerBookStatus.ReadyForEvaluation, ct) ?? throw new NotFoundException("Answer book");

    public Task<BookStateRow> StateAsync(int answerBookId, CancellationToken ct) =>
        BookStates.With(db, db.AnswerBooks.AsNoTracking().Where(b => b.Id == answerBookId)).FirstAsync(ct);

    /// <summary>Everyone who scanned or corrected the book, or sent it to, checked it for or accepted it from the AI.</summary>
    public async Task<HashSet<int>> MakersAsync(AnswerBook book, CancellationToken ct)
    {
        var makers = await approval.MakersAsync(book, ct);
        var id = book.Id;
        var readings = db.AnswerReadings.Where(r => r.AnswerBookId == id);
        var runs = db.EvaluationRuns.Where(r => r.AnswerBookId == id);
        var answers = db.ReadAnswers.Where(a => readings.Any(r => r.Id == a.ReadingId));
        makers.UnionWith(await readings.Where(r => r.RequestedBy != null).Select(r => r.RequestedBy!.Value).ToListAsync(ct));
        makers.UnionWith(await readings.Where(r => r.SentForMarkingBy != null).Select(r => r.SentForMarkingBy!.Value).ToListAsync(ct));
        makers.UnionWith(await answers.Where(a => a.ReviewedBy != null).Select(a => a.ReviewedBy!.Value).ToListAsync(ct));
        makers.UnionWith(await db.ReadAnswerChanges.Where(c => answers.Any(a => a.Id == c.ReadAnswerId)).Select(c => c.ChangedBy).ToListAsync(ct));
        makers.UnionWith(await runs.Where(r => r.RequestedBy != null).Select(r => r.RequestedBy!.Value).ToListAsync(ct));
        makers.UnionWith(await runs.Where(r => r.ChecksAcceptedBy != null).Select(r => r.ChecksAcceptedBy!.Value).ToListAsync(ct));
        return makers;
    }

    /// <summary>Why the signed-in user cannot check or change the marks of the book now; null when they can.</summary>
    public static string? CheckBlocker(AnswerBook book, EvaluationStage stage) =>
        book.Paper.Examination.IsFinished ? "This examination is closed, so its marks can no longer be changed." : Blocker(stage);

    /// <summary>Why the signed-in user cannot approve or reject the book now; null when they can.</summary>
    public async Task<string?> ApprovalBlockerAsync(AnswerBook book, EvaluationStage stage, CancellationToken ct)
    {
        if (CheckBlocker(book, stage) is { } blocker) return blocker;
        if (!currentUser.Permissions.Contains(Domain.Identity.Permissions.EvaluationsApprove))
            return "A Super Admin approves the marks once you have checked them.";
        var me = currentUser.RequireUserId();
        if ((await MakersAsync(book, ct)).Contains(me))
            return "You worked on this answer book (scanning it, or sending it to or checking it for the AI), so another Super Admin must approve its marks.";
        var sheet = db.MarkSheets.Where(s => s.AnswerBookId == book.Id && s.Status == MarkSheetStatus.InProgress);
        return await sheet.AnyAsync(s => s.ReviewerId == me || s.Marks.Any(m => m.MarkedBy == me), ct)
            ? "You checked or changed marks on this answer book, so another Super Admin must approve them." : null;
    }

    public static string? Blocker(EvaluationStage stage) => stage switch
    {
        EvaluationStage.AwaitingApproval or EvaluationStage.UnderReview => null,
        EvaluationStage.Approved => "The marks of this answer book are approved and final.",
        EvaluationStage.Returned => "This answer book was sent back. It returns here once it has been evaluated again.",
        EvaluationStage.NeedsCorrection => "The automated checks found problems. An Exam Admin must correct or accept them first.",
        EvaluationStage.Failed => "The AI evaluation failed. The book must be evaluated again first.",
        EvaluationStage.MappingReview => "Some answers are waiting to be tied to their questions before the AI marks them.",
        _ => "The AI has not finished with this answer book yet."
    };

    public Task<EvaluationRun?> LatestRunAsync(int answerBookId, CancellationToken ct) =>
        db.EvaluationRuns.AsNoTracking().Include(r => r.Recommendations).Where(r => r.AnswerBookId == answerBookId).OrderByDescending(r => r.Id).FirstOrDefaultAsync(ct);

    public Task<AnswerReading?> LatestReadingAsync(int answerBookId, CancellationToken ct) =>
        db.AnswerReadings.AsNoTracking().Where(r => r.AnswerBookId == answerBookId).OrderByDescending(r => r.Id).FirstOrDefaultAsync(ct);

    /// <summary>The run counts while it was made from the newest reading, or from before readings existed.</summary>
    public static bool IsFromReading(EvaluationRun? run, AnswerReading? reading) => run is not null && (reading is null || run.ReadingId == reading.Id);

    public Task<EvaluationPackageDto> PackageAsync(int paperId, CancellationToken ct) => mediator.Send(new GetEvaluationPackageQuery(paperId), ct);

    public Task<PaperVersion> PaperVersionAsync(int id, CancellationToken ct) => support.LoadPaperVersionAsync(id, ct);

    /// <summary>Recommendations count only while the answer key and rubric they were made from are still the approved ones.</summary>
    public static bool IsCurrent(EvaluationRun? run, EvaluationPackageDto package) => run is { Status: EvaluationStatus.Completed }
        && run.AnswerKeyId == package.AnswerKey.Id && run.RubricId == package.Rubric.Id && run.PaperVersionId == package.Paper.Id;

    /// <summary>Marks given under a rubric that has since been replaced do not carry over.</summary>
    public static bool IsUsable(MarkSheet? sheet, int rubricId) =>
        sheet is not null && (sheet.Status == MarkSheetStatus.Submitted || sheet.RubricId == rubricId);

    public static RecommendationDto ToDto(MarkRecommendation r) => new(r.Id, r.IsAnswered, r.Pages, r.Transcript, r.RecommendedMarks, r.ReadingConfidence, r.MappingConfidence,
        r.MarkingConfidence, JsonSerializer.Deserialize<List<CriterionResultDto>>(r.Criteria, JsonSerializerOptions.Web)!, r.Reasoning, r.Feedback, r.NeedsReview, r.ReviewReason);

    public static ExaminerMarkDto ToDto(ExaminerMark m) => new(m.Marks, m.Reason, m.Feedback, m.Counts, m.MarkedAt);

    public static List<UnmatchedDto> Unmatched(EvaluationRun? run) =>
        run?.Unmatched is { } json ? JsonSerializer.Deserialize<List<UnmatchedDto>>(json, JsonSerializerOptions.Web)! : [];

    /// <summary>The attempt rule each question stands under, such as "Attempt any 2 out of 3".</summary>
    public static Dictionary<int, string> AttemptRules(PaperVersion version)
    {
        var rules = new Dictionary<int, string>();
        foreach (var part in version.Parts)
            foreach (var root in PaperRules.Roots(part)) Walk(root, PaperRules.DescribeRule(part.AttemptCount, [.. PaperRules.Roots(part)]));
        return rules;

        void Walk(Question q, string rule)
        {
            if (q.Children.Count == 0) { rules[q.Id] = q.IsCompulsory ? "Compulsory" : q.ChoiceGroup is not null ? "One of the alternatives" : rule; return; }
            foreach (var child in q.Children) Walk(child, PaperRules.DescribeRule(q.AttemptCount, [.. q.Children]));
        }
    }
}

internal sealed class MarkingHandlers(IApplicationDbContext db, MarkingRules rules, IDocumentStorage storage, IAnonymousPageRenderer renderer, IDocumentInspector inspector,
    AuditService audit, ICurrentUser currentUser, TimeProvider clock) :
    IRequestHandler<GetMarkingBooksQuery, PagedResult<MarkingBookDto>>, IRequestHandler<GetMarkingQuery, MarkingDto>, IRequestHandler<GetMarkingPageQuery, StoredImageDto>,
    IRequestHandler<SaveMarkCommand>, IRequestHandler<ApproveMarksCommand, decimal>, IRequestHandler<RejectMarksCommand>, IRequestHandler<AcceptChecksCommand>
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<PagedResult<MarkingBookDto>> Handle(GetMarkingBooksQuery q, CancellationToken ct)
    {
        var books = db.AnswerBooks.AsNoTracking().Where(b => b.Status == AnswerBookStatus.ReadyForEvaluation);
        if (q.Search?.Trim() is { Length: > 0 } search) books = books.Where(b => b.Code.Contains(search) || b.Paper.Subject.Code.Contains(search));
        var rows = BookStates.With(db, books);
        rows = q.Filter switch
        {
            ControlFilter.ToCheck => rows.Where(x => x.Sheet!.Status == MarkSheetStatus.InProgress
                || x.Sheet == null && !x.Returned && x.RunIsCurrent && x.Run!.Status == EvaluationStatus.Completed && x.ChecksOk),
            ControlFilter.Approved => rows.At(EvaluationStage.Approved),
            ControlFilter.Returned => rows.At(EvaluationStage.Returned),
            _ => rows.Where(x => x.Sheet != null || x.Returned || x.RunIsCurrent && x.Run!.Status == EvaluationStatus.Completed && x.ChecksOk)
        };
        var page = await rows.OrderBy(x => x.Sheet!.Status == MarkSheetStatus.Submitted).ThenBy(x => x.Book.Id).Select(x => new
        {
            Row = x, x.Book.Id, x.Book.Code, Subject = x.Book.Paper.Subject.Code, SubjectName = x.Book.Paper.Subject.Name, x.Book.Paper.PaperType, x.Book.WrittenPages,
            Review = db.MarkRecommendations.Count(r => r.RunId == x.Run!.Id && r.NeedsReview),
            Questions = db.Questions.Count(question => question.Part.PaperVersionId == x.Book.PaperVersionId && !question.Children.Any()),
            Marked = (int?)x.Sheet!.Marks.Count ?? 0, Reviewer = x.Sheet.Reviewer.FullName, Maximum = x.Book.PaperVersion!.TotalMarks
        }).ToPagedResultAsync(q, ct);

        var items = new List<MarkingBookDto>();
        foreach (var x in page.Items)
        {
            var stage = EvaluationStages.Of(x.Row);
            var book = await rules.LoadAsync(x.Id, ct);
            var blocker = MarkingRules.CheckBlocker(book, stage);
            var canApprove = blocker is null && await rules.ApprovalBlockerAsync(book, stage, ct) is null;
            items.Add(new MarkingBookDto(x.Id, x.Code, x.Subject, x.SubjectName, x.PaperType, x.WrittenPages, stage, x.Row.RunIsCurrent ? x.Review : 0, x.Questions, x.Marked,
                x.Reviewer, x.Row.Sheet?.TotalMarks, x.Maximum, x.Row.Sheet?.SubmittedAt ?? (stage == EvaluationStage.Returned ? x.Row.RejectedAt : null), blocker is null, blocker, canApprove));
        }
        return new PagedResult<MarkingBookDto>(items, page.Page, page.PageSize, page.TotalCount);
    }

    public async Task<MarkingDto> Handle(GetMarkingQuery q, CancellationToken ct)
    {
        var book = await rules.LoadAsync(q.AnswerBookId, ct);
        var state = await rules.StateAsync(book.Id, ct);
        var stage = EvaluationStages.Of(state);
        var sheets = await db.MarkSheets.AsNoTracking().Include(s => s.Marks).Include(s => s.Reviewer).Include(s => s.Decider)
            .Where(s => s.AnswerBookId == book.Id).OrderByDescending(s => s.Id).ToListAsync(ct);
        var sheet = sheets.FirstOrDefault(s => s.Status != MarkSheetStatus.Rejected);
        var rejected = sheets.FirstOrDefault(s => s.Status == MarkSheetStatus.Rejected);
        var package = await rules.PackageAsync(book.PaperId, ct);
        var run = await rules.LatestRunAsync(book.Id, ct);
        var reading = await rules.LatestReadingAsync(book.Id, ct);
        var submitted = sheet?.Status == MarkSheetStatus.Submitted;
        // An approved book keeps showing the recommendations it was checked against.
        var current = MarkingRules.IsCurrent(run, package) && MarkingRules.IsFromReading(run, reading) || submitted && run?.Status == EvaluationStatus.Completed;
        var recommendations = current ? run!.Recommendations.ToDictionary(r => r.QuestionId) : [];
        var version = await rules.PaperVersionAsync(book.PaperVersionId!.Value, ct);
        var attempt = MarkingRules.AttemptRules(version);
        var answers = package.AnswerKey.Rows.ToDictionary(r => r.Question.Id, r => r.Answer);
        var rubric = package.Rubric.Rows.ToDictionary(r => r.Question.Id, r => r.Rule);
        var usable = submitted || MarkingRules.IsUsable(sheet, package.Rubric.Id);
        var marks = (usable ? sheet?.Marks.ToDictionary(m => m.QuestionId) : null) ?? [];
        var questions = PaperRules.Leaves(version).Select(question => new MarkingQuestionDto(question.Id, question.Part.Title, PaperRules.FullNumber(question), question.Text, question.AnswerType,
            question.MaximumMarks, attempt[question.Id], answers.GetValueOrDefault(question.Id), rubric.GetValueOrDefault(question.Id),
            recommendations.TryGetValue(question.Id, out var r) ? MarkingRules.ToDto(r) : null,
            marks.TryGetValue(question.Id, out var m) ? MarkingRules.ToDto(m) : null)).ToList();
        var pages = await db.AnswerBookPages.AsNoTracking().Where(p => p.AnswerBookId == book.Id).OrderBy(p => p.ScanSequence).ToListAsync(ct);
        var sent = current ? run!.PagesSent.ToHashSet() : [];
        var blocker = MarkingRules.CheckBlocker(book, stage);
        var approvalBlocker = await rules.ApprovalBlockerAsync(book, stage, ct);
        var acceptedBy = run?.ChecksAcceptedBy is { } acceptor ? await db.Users.Where(u => u.Id == acceptor).Select(u => u.FullName).FirstOrDefaultAsync(ct) : null;

        return new MarkingDto(book.Id, book.Code, book.Paper.Subject.Code, book.Paper.Subject.Name, book.Paper.PaperType, sheet?.Status, blocker is null, blocker,
            approvalBlocker is null, approvalBlocker, stage, blocker is null ? Notice(run) : null,
            current ? PaperRules.Total(version, recommendations.ToDictionary(x => x.Key, x => x.Value.RecommendedMarks)).Total : null,
            (submitted ? sheet!.TotalMarks : null) ?? PaperRules.Total(version, marks.ToDictionary(x => x.Key, x => x.Value.Marks)).Total, version.TotalMarks,
            sheet?.Comment, sheet?.SubmittedAt, sheet?.Reviewer.FullName, sheet?.Decider?.FullName, current ? run!.CheckProblems : [], acceptedBy, run?.ChecksNote,
            rejected is null ? null : new RejectionDto((rejected.Decider ?? rejected.Reviewer).FullName, rejected.SubmittedAt!.Value, rejected.Comment!),
            package.Rubric.Instructions, questions,
            [.. pages.Select(p => new MarkingPageDto(p.ScanSequence, p.IsCover, sent.Contains(p.ScanSequence), p.Classification))], current ? MarkingRules.Unmatched(run) : []);
    }

    private static string Notice(EvaluationRun? run) => run is { PagesWithheld.Count: > 0 }
            ? $"The AI did not read page {string.Join(", ", run.PagesWithheld)}, because the barcode on it could not be covered. Read it yourself, and the writing lines on the cover too."
            : "The AI never sees the cover. Check the writing lines at the bottom of it yourself.";

    public async Task<StoredImageDto> Handle(GetMarkingPageQuery q, CancellationToken ct)
    {
        var book = await rules.LoadAsync(q.AnswerBookId, ct);
        var page = await db.AnswerBookPages.AsNoTracking().Include(p => p.ScannedFile).FirstOrDefaultAsync(p => p.AnswerBookId == book.Id && p.ScanSequence == q.Number, ct)
            ?? throw new NotFoundException("Page");
        var content = await storage.ReadAsync(page.ScannedFile.StorageKey, ct);
        var source = new ScanPageSource(content, page.ScannedFile.ContentType, page.FilePage);
        if (page.IsCover)
            return new StoredImageDto(renderer.RenderCoverWriting(source, page.RotationDegrees)
                ?? throw new BusinessRuleException("The writing lines of this cover could not be separated from the candidate's details. Ask the scanning office to check it."), "image/jpeg");
        // A page whose barcode cannot be covered is still shown to the reviewer, who has to read it.
        return renderer.Render(source, page.RotationDegrees, false) is { } jpeg ? new StoredImageDto(jpeg, "image/jpeg")
            : new StoredImageDto(inspector.RenderPage(content, page.ScannedFile.ContentType, page.FilePage), "image/png");
    }

    /// <summary>The book, once the signed-in user may check its marks.</summary>
    private async Task<AnswerBook> LoadForCheckAsync(int answerBookId, CancellationToken ct)
    {
        var book = await rules.LoadAsync(answerBookId, ct);
        var stage = EvaluationStages.Of(await rules.StateAsync(book.Id, ct));
        if (MarkingRules.CheckBlocker(book, stage) is { } blocker) throw new BusinessRuleException(blocker);
        return book;
    }

    /// <summary>The book, once the signed-in user may approve or reject it.</summary>
    private async Task<AnswerBook> LoadForDecisionAsync(int answerBookId, CancellationToken ct)
    {
        var book = await rules.LoadAsync(answerBookId, ct);
        var stage = EvaluationStages.Of(await rules.StateAsync(book.Id, ct));
        if (await rules.ApprovalBlockerAsync(book, stage, ct) is { } blocker) throw new BusinessRuleException(blocker);
        return book;
    }

    public async Task Handle(SaveMarkCommand c, CancellationToken ct)
    {
        var book = await LoadForCheckAsync(c.AnswerBookId, ct);
        var me = currentUser.RequireUserId();
        var sheet = await db.MarkSheets.Include(s => s.Marks).FirstOrDefaultAsync(s => s.AnswerBookId == book.Id && s.Status != MarkSheetStatus.Rejected, ct);
        var package = await rules.PackageAsync(book.PaperId, ct);
        if (package.Paper.Id != book.PaperVersionId) throw new BusinessRuleException("The paper has a newer version than the one this answer book was approved for.");
        var question = package.AnswerKey.Rows.Select(r => r.Question).FirstOrDefault(x => x.Id == c.QuestionId) ?? throw new NotFoundException("Question");
        if (c.Marks > question.MaximumMarks) throw new BusinessRuleException($"Question {question.Number} carries {question.MaximumMarks:0.##} marks at most.");

        var run = await rules.LatestRunAsync(book.Id, ct);
        var reading = await rules.LatestReadingAsync(book.Id, ct);
        var recommendation = MarkingRules.IsCurrent(run, package) && MarkingRules.IsFromReading(run, reading) ? run!.Recommendations.FirstOrDefault(r => r.QuestionId == question.Id) : null;
        if (recommendation?.Id != c.RecommendationId) throw new ConflictException("The AI recommendation changed since this page was opened. Reload and look at it again.");
        var reason = c.Reason.NullIfBlank();
        if (recommendation is not null && recommendation.RecommendedMarks != c.Marks && reason is null)
            throw new BusinessRuleException($"Say why your mark differs from the recommended {recommendation.RecommendedMarks:0.##}.");

        await db.InTransactionAsync(async () =>
        {
            if (sheet is not null && !MarkingRules.IsUsable(sheet, package.Rubric.Id))
            {
                audit.AddFor(book, AuditActions.MarkingRestarted, $"Started the check of answer book {book.Code} again, because the rubric changed.",
                    new { previousReviewer = sheet.ReviewerId, previousRubric = sheet.RubricId, marks = sheet.Marks.Select(m => new { m.QuestionId, m.Marks, m.Reason }) });
                db.MarkSheets.Remove(sheet);
                await db.SaveChangesAsync(ct);
                sheet = null;
            }
            if (sheet is null)
                db.MarkSheets.Add(sheet = new MarkSheet
                {
                    AnswerBookId = book.Id, ReviewerId = me, PaperVersionId = package.Paper.Id, RubricId = package.Rubric.Id, MaximumMarks = package.Paper.TotalMarks
                });

            var mark = sheet.Marks.FirstOrDefault(m => m.QuestionId == question.Id);
            var before = mark is null ? null : new { mark.Marks, mark.Reason };
            if (mark is null) sheet.Marks.Add(mark = new ExaminerMark { QuestionId = question.Id });
            (mark.Marks, mark.Reason, mark.Feedback, mark.RecommendationId, mark.MarkedAt, mark.MarkedBy) = (c.Marks, reason, c.Feedback.NullIfBlank(), recommendation?.Id, Now, me);
            sheet.MarksUpdatedAt = Now;
            audit.AddFor(book, AuditActions.MarkRecorded, $"Gave {c.Marks:0.##} of {question.MaximumMarks:0.##} for question {question.Number} of answer book {book.Code}.",
                new { question = question.Id, part = question.Part, recommended = recommendation?.RecommendedMarks, before, after = new { mark.Marks, mark.Reason } });
            await db.SaveChangesAsync(ct);
        }, ct);
    }

    public async Task<decimal> Handle(ApproveMarksCommand c, CancellationToken ct)
    {
        var book = await LoadForDecisionAsync(c.AnswerBookId, ct);
        var sheet = await db.MarkSheets.Include(s => s.Marks).FirstOrDefaultAsync(s => s.AnswerBookId == book.Id && s.Status != MarkSheetStatus.Rejected, ct);
        var package = await rules.PackageAsync(book.PaperId, ct);
        if (!MarkingRules.IsUsable(sheet, package.Rubric.Id)) sheet = null;
        var version = await rules.PaperVersionAsync(book.PaperVersionId!.Value, ct);
        var missing = PaperRules.Leaves(version).Where(q => sheet?.Marks.Any(m => m.QuestionId == q.Id) != true).ToList();
        if (missing.Count > 0)
            throw new BusinessRuleException($"{missing.Count} question{(missing.Count == 1 ? " has" : "s have")} no mark yet: {string.Join(", ", missing.Take(8).Select(PaperRules.FullNumber))}{(missing.Count > 8 ? " and others" : "")}. Confirm or give a mark for every question; give 0 for one that was not answered.");

        var (total, counted) = PaperRules.Total(version, sheet!.Marks.ToDictionary(m => m.QuestionId, m => m.Marks));
        await db.InTransactionAsync(async () =>
        {
            // The marks first: once the sheet is approved the database lets no mark change.
            foreach (var mark in sheet.Marks) mark.Counts = counted.Contains(mark.QuestionId);
            sheet.MarksUpdatedAt = Now;
            await db.SaveChangesAsync(ct);
            (sheet.Status, sheet.SubmittedAt, sheet.TotalMarks, sheet.Comment, sheet.DecidedBy) = (MarkSheetStatus.Submitted, Now, total, c.Comment.NullIfBlank(), currentUser.RequireUserId());
            audit.AddFor(book, AuditActions.MarksSubmitted, $"Approved {total:0.##} of {sheet.MaximumMarks:0.##} marks for answer book {book.Code}. They are final.",
                new { sheet = sheet.Id, total });
            await db.SaveChangesAsync(ct);
        }, ct);
        return total;
    }

    public async Task Handle(RejectMarksCommand c, CancellationToken ct)
    {
        var book = await LoadForDecisionAsync(c.AnswerBookId, ct);
        var package = await rules.PackageAsync(book.PaperId, ct);
        var sheet = await db.MarkSheets.Include(s => s.Marks).FirstOrDefaultAsync(s => s.AnswerBookId == book.Id && s.Status != MarkSheetStatus.Rejected, ct);
        var me = currentUser.RequireUserId();
        // Rejected before anyone checked it: the rejection is the whole check.
        if (sheet is null)
            db.MarkSheets.Add(sheet = new MarkSheet
            {
                AnswerBookId = book.Id, ReviewerId = me, PaperVersionId = package.Paper.Id, RubricId = package.Rubric.Id, MaximumMarks = package.Paper.TotalMarks
            });
        // The marks checked so far stay with the rejected check.
        (sheet.Status, sheet.SubmittedAt, sheet.Comment, sheet.DecidedBy) = (MarkSheetStatus.Rejected, Now, c.Reason.Trim(), me);
        audit.AddFor(book, AuditActions.MarksRejected, $"Sent answer book {book.Code} back: {c.Reason.Trim()}",
            new { marks = sheet.Marks.Select(m => new { m.QuestionId, m.Marks, m.Reason }) });
        await db.SaveChangesAsync(ct);
    }

    public async Task Handle(AcceptChecksCommand c, CancellationToken ct)
    {
        var book = await rules.LoadAsync(c.AnswerBookId, ct);
        var state = await rules.StateAsync(book.Id, ct);
        if (EvaluationStages.Of(state) != EvaluationStage.NeedsCorrection)
            throw new BusinessRuleException("Only a book whose automated checks found problems can be accepted.");
        var run = await db.EvaluationRuns.FirstAsync(r => r.Id == state.Run!.Id, ct);
        (run.ChecksAcceptedBy, run.ChecksAcceptedAt, run.ChecksNote) = (currentUser.RequireUserId(), Now, c.Reason.Trim());
        audit.AddFor(book, AuditActions.EvaluationChecksAccepted, $"Accepted the problems the automated checks found in answer book {book.Code}, so it goes to Physical Examination Control.",
            new { problems = run.CheckProblems, reason = run.ChecksNote });
        await db.SaveChangesAsync(ct);
    }
}
