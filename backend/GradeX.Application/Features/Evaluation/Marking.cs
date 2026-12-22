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

/// <summary>An allocated book as the examiner sees it: by its code, never by candidate, roll number or barcode.</summary>
public sealed record MarkingBookDto(int AnswerBookId, string Code, string SubjectCode, string SubjectName, string PaperType, int WrittenPages,
    EvaluationStatus? Evaluation, int NeedsReview, int Questions, int Marked, MarkSheetStatus? Status, decimal? TotalMarks, decimal MaximumMarks, DateTime? SubmittedAt);

public sealed record RecommendationDto(int Id, bool IsAnswered, IReadOnlyList<int> Pages, string? Transcript, decimal RecommendedMarks, decimal ReadingConfidence,
    decimal MappingConfidence, decimal MarkingConfidence, IReadOnlyList<CriterionResultDto> Criteria, string? Reasoning, string? Feedback, bool NeedsReview, string? ReviewReason);
public sealed record ExaminerMarkDto(decimal Marks, string? Reason, string? Feedback, bool? Counts, DateTime MarkedAt);
public sealed record MarkingQuestionDto(int Id, string Part, string Number, string Text, AnswerType AnswerType, decimal MaximumMarks, string AttemptRule,
    AnswerDto? Answer, RubricRuleDto? Rule, RecommendationDto? Recommendation, ExaminerMarkDto? Mark);
public sealed record MarkingPageDto(int Number, bool IsCover, bool ReadByAi, PageClassification Classification);
public sealed record UnmatchedDto(int Page, string Transcript, string Note);
/// <summary>
/// RecommendedTotal and CurrentTotal follow the attempt rules: where more questions were answered than asked for, the best
/// count. Notice explains why there are no recommendations, or what the AI did not read.
/// </summary>
public sealed record MarkingDto(int AnswerBookId, string Code, string SubjectCode, string SubjectName, string PaperType, MarkSheetStatus? Status, bool CanMark,
    EvaluationStatus? Evaluation, string? Notice, decimal? RecommendedTotal, decimal CurrentTotal, decimal MaximumMarks, string? Comment, DateTime? SubmittedAt,
    string? RubricInstructions, IReadOnlyList<MarkingQuestionDto> Questions, IReadOnlyList<MarkingPageDto> Pages, IReadOnlyList<UnmatchedDto> Unmatched);

/// <summary>The signed-in examiner's allocated books that are ready to mark. Submitted: null for all.</summary>
public sealed record GetMyMarkingBooksQuery(string? Search = null, bool? Submitted = null, int Page = 1, int PageSize = 10) : IRequest<PagedResult<MarkingBookDto>>, IPagedQuery;
public sealed record GetMarkingQuery(int AnswerBookId) : IRequest<MarkingDto>;
/// <summary>A page for the examiner, with the barcode covered. Of the cover only the writing lines are shown.</summary>
public sealed record GetMarkingPageQuery(int AnswerBookId, int Number) : IRequest<StoredImageDto>;
/// <summary>Confirms or changes the mark of one question. A mark that differs from the recommendation needs a reason.</summary>
public sealed record SaveMarkCommand(int AnswerBookId, int QuestionId, decimal Marks, string? Reason, string? Feedback, int? RecommendationId) : IRequest;
/// <summary>Submits the marks once every question has one. They are then locked.</summary>
public sealed record SubmitMarksCommand(int AnswerBookId, string? Comment) : IRequest<decimal>;

internal sealed class GetMyMarkingBooksValidator : AbstractValidator<GetMyMarkingBooksQuery>
{
    public GetMyMarkingBooksValidator() { this.AddPagingRules(); RuleFor(q => q.Search).MaximumLength(30); }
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
internal sealed class SubmitMarksValidator : AbstractValidator<SubmitMarksCommand>
{
    public SubmitMarksValidator() => RuleFor(c => c.Comment).MaximumLength(1000);
}

/// <summary>Loads what marking needs, and checks that the book is the examiner's own.</summary>
public sealed class MarkingRules(IApplicationDbContext db, ICurrentUser currentUser, ISender mediator, MarkingSupport support)
{
    /// <summary>The book, if it is allocated to the current user. Others are told it does not exist.</summary>
    public async Task<(AnswerBook Book, ExaminerAssignment Assignment)> LoadOwnAsync(int answerBookId, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var book = await db.AnswerBooks.Include(b => b.Paper).ThenInclude(p => p.Subject).Include(b => b.Paper.Examination)
            .FirstOrDefaultAsync(b => b.Id == answerBookId && b.Status == AnswerBookStatus.ReadyForEvaluation, ct) ?? throw new NotFoundException("Answer book");
        var assignment = await db.AnswerBookAllocations.Where(a => a.RegistrationSubjectId == book.RegistrationSubjectId && a.PaperId == book.PaperId && a.Assignment.ExaminerId == userId)
            .Select(a => a.Assignment).FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Answer book");
        return (book, assignment);
    }

    public Task<EvaluationRun?> LatestRunAsync(int answerBookId, CancellationToken ct) =>
        db.EvaluationRuns.AsNoTracking().Include(r => r.Recommendations).Where(r => r.AnswerBookId == answerBookId).OrderByDescending(r => r.Id).FirstOrDefaultAsync(ct);

    public Task<EvaluationPackageDto> PackageAsync(int paperId, CancellationToken ct) => mediator.Send(new GetEvaluationPackageQuery(paperId), ct);

    public Task<PaperVersion> PaperVersionAsync(int id, CancellationToken ct) => support.LoadPaperVersionAsync(id, ct);

    /// <summary>Recommendations count only while the answer key and rubric they were made from are still the approved ones.</summary>
    public static bool IsCurrent(EvaluationRun? run, EvaluationPackageDto package) => run is { Status: EvaluationStatus.Completed }
        && run.AnswerKeyId == package.AnswerKey.Id && run.RubricId == package.Rubric.Id && run.PaperVersionId == package.Paper.Id;

    /// <summary>Marks begun by another examiner, or under a rubric that has since been replaced, do not carry over.</summary>
    public static bool IsUsable(MarkSheet? sheet, int examinerId, int rubricId) =>
        sheet is not null && sheet.ExaminerId == examinerId && (sheet.Status == MarkSheetStatus.Submitted || sheet.RubricId == rubricId);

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
    IRequestHandler<GetMyMarkingBooksQuery, PagedResult<MarkingBookDto>>, IRequestHandler<GetMarkingQuery, MarkingDto>, IRequestHandler<GetMarkingPageQuery, StoredImageDto>,
    IRequestHandler<SaveMarkCommand>, IRequestHandler<SubmitMarksCommand, decimal>
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public Task<PagedResult<MarkingBookDto>> Handle(GetMyMarkingBooksQuery q, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var books = db.AnswerBooks.AsNoTracking().Where(b => b.Status == AnswerBookStatus.ReadyForEvaluation && db.AnswerBookAllocations.Any(a =>
            a.RegistrationSubjectId == b.RegistrationSubjectId && a.PaperId == b.PaperId && a.Assignment.ExaminerId == userId));
        if (q.Search?.Trim() is { Length: > 0 } search) books = books.Where(b => b.Code.Contains(search) || b.Paper.Subject.Code.Contains(search));
        if (q.Submitted is { } submitted)
            books = books.Where(b => db.MarkSheets.Any(s => s.AnswerBookId == b.Id && s.ExaminerId == userId && s.Status == MarkSheetStatus.Submitted) == submitted);
        return books.OrderBy(b => db.MarkSheets.Any(s => s.AnswerBookId == b.Id && s.Status == MarkSheetStatus.Submitted)).ThenBy(b => b.Id).Select(b => new
        {
            Book = b, Run = db.EvaluationRuns.Where(r => r.AnswerBookId == b.Id).OrderByDescending(r => r.Id).FirstOrDefault(),
            Sheet = db.MarkSheets.FirstOrDefault(s => s.AnswerBookId == b.Id && s.ExaminerId == userId)
        }).Select(x => new MarkingBookDto(x.Book.Id, x.Book.Code, x.Book.Paper.Subject.Code, x.Book.Paper.Subject.Name, x.Book.Paper.PaperType, x.Book.WrittenPages,
            (EvaluationStatus?)x.Run!.Status, db.MarkRecommendations.Count(r => r.RunId == x.Run.Id && r.NeedsReview),
            db.Questions.Count(question => question.Part.PaperVersionId == x.Book.PaperVersionId && !question.Children.Any()),
            (int?)x.Sheet!.Marks.Count ?? 0, (MarkSheetStatus?)x.Sheet.Status, x.Sheet.TotalMarks, x.Book.PaperVersion!.TotalMarks, x.Sheet.SubmittedAt)).ToPagedResultAsync(q, ct);
    }

    public async Task<MarkingDto> Handle(GetMarkingQuery q, CancellationToken ct)
    {
        var (book, assignment) = await rules.LoadOwnAsync(q.AnswerBookId, ct);
        var sheet = await db.MarkSheets.AsNoTracking().Include(s => s.Marks).FirstOrDefaultAsync(s => s.AnswerBookId == book.Id, ct);
        var package = await rules.PackageAsync(book.PaperId, ct);
        if (!MarkingRules.IsUsable(sheet, assignment.ExaminerId, package.Rubric.Id)) sheet = null;
        var run = await rules.LatestRunAsync(book.Id, ct);
        var submitted = sheet?.Status == MarkSheetStatus.Submitted;
        // A submitted book keeps showing the recommendations it was marked with.
        var current = MarkingRules.IsCurrent(run, package) || submitted && run?.Status == EvaluationStatus.Completed;
        var recommendations = current ? run!.Recommendations.ToDictionary(r => r.QuestionId) : [];
        var version = await rules.PaperVersionAsync(book.PaperVersionId!.Value, ct);
        var attempt = MarkingRules.AttemptRules(version);
        var answers = package.AnswerKey.Rows.ToDictionary(r => r.Question.Id, r => r.Answer);
        var rubric = package.Rubric.Rows.ToDictionary(r => r.Question.Id, r => r.Rule);
        var marks = sheet?.Marks.ToDictionary(m => m.QuestionId) ?? [];
        var questions = PaperRules.Leaves(version).Select(question => new MarkingQuestionDto(question.Id, question.Part.Title, PaperRules.FullNumber(question), question.Text, question.AnswerType,
            question.MaximumMarks, attempt[question.Id], answers.GetValueOrDefault(question.Id), rubric.GetValueOrDefault(question.Id),
            recommendations.TryGetValue(question.Id, out var r) ? MarkingRules.ToDto(r) : null,
            marks.TryGetValue(question.Id, out var m) ? MarkingRules.ToDto(m) : null)).ToList();
        var pages = await db.AnswerBookPages.AsNoTracking().Where(p => p.AnswerBookId == book.Id).OrderBy(p => p.ScanSequence).ToListAsync(ct);
        var sent = current ? run!.PagesSent.ToHashSet() : [];
        var problem = Problem(book, assignment);

        return new MarkingDto(book.Id, book.Code, book.Paper.Subject.Code, book.Paper.Subject.Name, book.Paper.PaperType, sheet?.Status, !submitted && problem is null,
            run?.Status, submitted ? null : problem ?? Notice(run, current),
            current ? PaperRules.Total(version, recommendations.ToDictionary(x => x.Key, x => x.Value.RecommendedMarks)).Total : null,
            sheet?.TotalMarks ?? PaperRules.Total(version, marks.ToDictionary(x => x.Key, x => x.Value.Marks)).Total, version.TotalMarks, sheet?.Comment, sheet?.SubmittedAt,
            package.Rubric.Instructions, questions,
            [.. pages.Select(p => new MarkingPageDto(p.ScanSequence, p.IsCover, sent.Contains(p.ScanSequence), p.Classification))], current ? MarkingRules.Unmatched(run) : []);
    }

    private static string? Problem(AnswerBook book, ExaminerAssignment assignment) =>
        book.Paper.Examination.IsFinished ? "This examination is closed, so its marks can no longer be changed."
        : assignment.Status is not (AssignmentStatus.Assigned or AssignmentStatus.InProgress) ? "Your assignment for this paper is closed." : null;

    private static string Notice(EvaluationRun? run, bool current) => run switch
    {
        null => "This book has not been evaluated by the AI. Mark each answer from the scanned pages.",
        { IsActive: true } => "The AI is evaluating this book now. Marking opens when it has finished.",
        { Status: EvaluationStatus.Failed } => $"The AI evaluation failed. {run.Error} Mark each answer from the scanned pages, or ask for it to be started again.",
        _ when !current => "The answer key or rubric changed after the AI evaluated this book, so its recommendations are not shown. Ask for a new evaluation, or mark from the scanned pages.",
        { PagesWithheld.Count: > 0 } => $"The AI did not read page {string.Join(", ", run.PagesWithheld)}, because the barcode on it could not be covered. Read it yourself, and the writing lines on the cover too.",
        _ => "The AI never sees the cover. Check the writing lines at the bottom of it yourself."
    };

    public async Task<StoredImageDto> Handle(GetMarkingPageQuery q, CancellationToken ct)
    {
        var (book, _) = await rules.LoadOwnAsync(q.AnswerBookId, ct);
        var page = await db.AnswerBookPages.AsNoTracking().Include(p => p.ScannedFile).FirstOrDefaultAsync(p => p.AnswerBookId == book.Id && p.ScanSequence == q.Number, ct)
            ?? throw new NotFoundException("Page");
        var content = await storage.ReadAsync(page.ScannedFile.StorageKey, ct);
        var source = new ScanPageSource(content, page.ScannedFile.ContentType, page.FilePage);
        if (page.IsCover)
            return new StoredImageDto(renderer.RenderCoverWriting(source, page.RotationDegrees)
                ?? throw new BusinessRuleException("The writing lines of this cover could not be separated from the candidate's details. Ask the scanning office to check it."), "image/jpeg");
        // A page whose barcode cannot be covered is still shown to the examiner, who has to read it.
        return renderer.Render(source, page.RotationDegrees, false) is { } jpeg ? new StoredImageDto(jpeg, "image/jpeg")
            : new StoredImageDto(inspector.RenderPage(content, page.ScannedFile.ContentType, page.FilePage), "image/png");
    }

    public async Task Handle(SaveMarkCommand c, CancellationToken ct)
    {
        var (book, assignment) = await rules.LoadOwnAsync(c.AnswerBookId, ct);
        if (Problem(book, assignment) is { } problem) throw new BusinessRuleException(problem);
        var sheet = await db.MarkSheets.Include(s => s.Marks).FirstOrDefaultAsync(s => s.AnswerBookId == book.Id, ct);
        if (sheet?.Status == MarkSheetStatus.Submitted) throw new BusinessRuleException("The marks of this answer book are submitted, so they can no longer be changed.");
        var package = await rules.PackageAsync(book.PaperId, ct);
        if (package.Paper.Id != book.PaperVersionId) throw new BusinessRuleException("The paper has a newer version than the one this answer book was approved for.");
        var question = package.AnswerKey.Rows.Select(r => r.Question).FirstOrDefault(x => x.Id == c.QuestionId) ?? throw new NotFoundException("Question");
        if (c.Marks > question.MaximumMarks) throw new BusinessRuleException($"Question {question.Number} carries {question.MaximumMarks:0.##} marks at most.");

        var run = await rules.LatestRunAsync(book.Id, ct);
        if (run?.IsActive == true) throw new BusinessRuleException("The AI is evaluating this book now. Wait until it has finished, then mark it.");
        var recommendation = MarkingRules.IsCurrent(run, package) ? run!.Recommendations.FirstOrDefault(r => r.QuestionId == question.Id) : null;
        if (recommendation?.Id != c.RecommendationId) throw new ConflictException("The AI recommendation changed since this page was opened. Reload and look at it again.");
        var reason = c.Reason.NullIfBlank();
        if (recommendation is not null && recommendation.RecommendedMarks != c.Marks && reason is null)
            throw new BusinessRuleException($"Say why your mark differs from the recommended {recommendation.RecommendedMarks:0.##}.");

        await db.InTransactionAsync(async () =>
        {
            if (sheet is not null && !MarkingRules.IsUsable(sheet, assignment.ExaminerId, package.Rubric.Id))
            {
                audit.AddFor(book, AuditActions.MarkingRestarted, $"Started the marking of answer book {book.Code} again, because the examiner or the rubric changed.",
                    new { previousExaminer = sheet.ExaminerId, previousRubric = sheet.RubricId, marks = sheet.Marks.Select(m => new { m.QuestionId, m.Marks, m.Reason }) });
                db.MarkSheets.Remove(sheet);
                await db.SaveChangesAsync(ct);
                sheet = null;
            }
            if (sheet is null)
                db.MarkSheets.Add(sheet = new MarkSheet
                {
                    AnswerBookId = book.Id, ExaminerId = assignment.ExaminerId, PaperVersionId = package.Paper.Id, RubricId = package.Rubric.Id, MaximumMarks = package.Paper.TotalMarks
                });
            if (assignment.Status == AssignmentStatus.Assigned) assignment.Status = AssignmentStatus.InProgress;

            var mark = sheet.Marks.FirstOrDefault(m => m.QuestionId == question.Id);
            var before = mark is null ? null : new { mark.Marks, mark.Reason };
            if (mark is null) sheet.Marks.Add(mark = new ExaminerMark { QuestionId = question.Id });
            (mark.Marks, mark.Reason, mark.Feedback, mark.RecommendationId, mark.MarkedAt) = (c.Marks, reason, c.Feedback.NullIfBlank(), recommendation?.Id, Now);
            sheet.MarksUpdatedAt = Now;
            audit.AddFor(book, AuditActions.MarkRecorded, $"Gave {c.Marks:0.##} of {question.MaximumMarks:0.##} for question {question.Number} of answer book {book.Code}.",
                new { question = question.Id, part = question.Part, recommended = recommendation?.RecommendedMarks, before, after = new { mark.Marks, mark.Reason } });
            await db.SaveChangesAsync(ct);
        }, ct);
    }

    public async Task<decimal> Handle(SubmitMarksCommand c, CancellationToken ct)
    {
        var (book, assignment) = await rules.LoadOwnAsync(c.AnswerBookId, ct);
        if (Problem(book, assignment) is { } problem) throw new BusinessRuleException(problem);
        var sheet = await db.MarkSheets.Include(s => s.Marks).FirstOrDefaultAsync(s => s.AnswerBookId == book.Id, ct);
        if (sheet?.Status == MarkSheetStatus.Submitted) throw new BusinessRuleException("The marks of this answer book are already submitted.");
        var package = await rules.PackageAsync(book.PaperId, ct);
        if (!MarkingRules.IsUsable(sheet, assignment.ExaminerId, package.Rubric.Id)) sheet = null;
        var version = await rules.PaperVersionAsync(book.PaperVersionId!.Value, ct);
        var missing = PaperRules.Leaves(version).Where(q => sheet?.Marks.Any(m => m.QuestionId == q.Id) != true).ToList();
        if (missing.Count > 0)
            throw new BusinessRuleException($"{missing.Count} question{(missing.Count == 1 ? " has" : "s have")} no mark yet: {string.Join(", ", missing.Take(8).Select(PaperRules.FullNumber))}{(missing.Count > 8 ? " and others" : "")}. Give 0 for a question that was not answered.");

        var (total, counted) = PaperRules.Total(version, sheet!.Marks.ToDictionary(m => m.QuestionId, m => m.Marks));
        await db.InTransactionAsync(async () =>
        {
            // The marks first: once the sheet is submitted the database lets no mark change.
            foreach (var mark in sheet.Marks) mark.Counts = counted.Contains(mark.QuestionId);
            sheet.MarksUpdatedAt = Now;
            await db.SaveChangesAsync(ct);
            (sheet.Status, sheet.SubmittedAt, sheet.TotalMarks, sheet.Comment) = (MarkSheetStatus.Submitted, Now, total, c.Comment.NullIfBlank());
            audit.AddFor(book, AuditActions.MarksSubmitted, $"Submitted {total:0.##} of {sheet.MaximumMarks:0.##} marks for answer book {book.Code}.", new { sheet = sheet.Id, total });
            await db.SaveChangesAsync(ct);
        }, ct);
        return total;
    }
}
