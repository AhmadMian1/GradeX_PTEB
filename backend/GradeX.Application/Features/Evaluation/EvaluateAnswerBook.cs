using System.Text.Json;
using GradeX.Application.Common;
using GradeX.Application.Features.Marking;
using GradeX.Application.Features.Users;
using GradeX.Application.Security;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using GradeX.Domain.Evaluation;
using GradeX.Domain.Scanning;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GradeX.Application.Features.Evaluation;

/// <summary>Evaluates the longest waiting answer book. Returns false when nothing is waiting. Sent by the background worker only.</summary>
public sealed record EvaluateNextAnswerBookCommand : IRequest<bool>;
/// <summary>Puts evaluations back in the queue that were cut off by a restart.</summary>
public sealed record RequeueInterruptedEvaluationsCommand : IRequest;
/// <summary>Sends one handed-over book for AI evaluation, or evaluates it again before marking has started.</summary>
public sealed record RequestEvaluationCommand(int AnswerBookId) : IRequest;
/// <summary>Sends every handed-over book that has never been evaluated. Returns how many were queued.</summary>
public sealed record EvaluateWaitingBooksCommand(int? PaperId) : IRequest<int>;

/// <summary>Puts books in the evaluation queue.</summary>
public sealed class EvaluationQueueing(IApplicationDbContext db, IAnswerEvaluator evaluator, IEvaluationQueue queue, TimeProvider clock)
{
    /// <summary>On hand-over, when the AI service is set up to run by itself.</summary>
    public void QueueOnHandOver(AnswerBook book)
    {
        if (evaluator.IsConfigured && evaluator.IsAutomatic) Queue(book, null);
    }

    public void Queue(AnswerBook book, int? userId) => db.EvaluationRuns.Add(new EvaluationRun
    {
        AnswerBookId = book.Id, PaperVersionId = book.PaperVersionId!.Value, Status = EvaluationStatus.Queued, RequestedBy = userId, RequestedAt = clock.GetUtcNow().UtcDateTime
    });

    public void Notify() => queue.Notify();

    public void EnsureConfigured()
    {
        if (!evaluator.IsConfigured)
            throw new BusinessRuleException("AI evaluation is not set up yet: the server has no API key for it. Examiners can still mark answer books by hand.");
    }
}

/// <summary>A criterion of the rubric with the marks recommended for it, as stored.</summary>
public sealed record CriterionResultDto(string Description, decimal MaximumMarks, decimal Marks, string Reason);

/// <summary>
/// Has one answer book read and marked by the AI service. Only inside pages with their barcode covered leave the server,
/// with the questions, the approved answer key and rubric; never the cover, the name, the roll number or the barcode.
/// Whatever comes back is checked against the rubric here, and stored as recommendations only.
/// </summary>
internal sealed class EvaluateAnswerBookHandlers(IApplicationDbContext db, IDocumentStorage storage, IAnonymousPageRenderer renderer, IAnswerEvaluator evaluator,
    EvaluationQueueing queueing, ISender mediator, AuditService audit, ICurrentUser currentUser, TimeProvider clock, ILogger<EvaluateAnswerBookHandlers> logger) :
    IRequestHandler<EvaluateNextAnswerBookCommand, bool>, IRequestHandler<RequeueInterruptedEvaluationsCommand>, IRequestHandler<RequestEvaluationCommand>,
    IRequestHandler<EvaluateWaitingBooksCommand, int>
{
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(30);
    private const int MaximumAttempts = 3;
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task Handle(RequeueInterruptedEvaluationsCommand request, CancellationToken ct)
    {
        foreach (var run in await db.EvaluationRuns.Where(r => r.Status == EvaluationStatus.Running).ToListAsync(ct))
        {
            if (run.Attempts < MaximumAttempts) { run.Status = EvaluationStatus.Queued; continue; }
            (run.Status, run.Error, run.CompletedAt) = (EvaluationStatus.Failed, "The evaluation was interrupted several times. Start it again.", Now);
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task Handle(RequestEvaluationCommand c, CancellationToken ct)
    {
        queueing.EnsureConfigured();
        var book = await db.AnswerBooks.FirstOrDefaultAsync(b => b.Id == c.AnswerBookId, ct) ?? throw new NotFoundException("Answer book");
        if (book.Status != AnswerBookStatus.ReadyForEvaluation) throw new BusinessRuleException("Only an approved answer book that is ready for evaluation can be evaluated.");
        if (await db.EvaluationRuns.AnyAsync(r => r.AnswerBookId == book.Id && (r.Status == EvaluationStatus.Queued || r.Status == EvaluationStatus.Running), ct))
            throw new ConflictException("This answer book is already being evaluated.");
        // New recommendations under an examiner's hands would change what they have already confirmed.
        if (await db.MarkSheets.AnyAsync(s => s.AnswerBookId == book.Id && s.Marks.Any(), ct))
            throw new BusinessRuleException("The examiner has started marking this answer book, so it cannot be evaluated again.");
        queueing.Queue(book, currentUser.RequireUserId());
        audit.AddFor(book, AuditActions.EvaluationRequested, $"Sent answer book {book.Code} for AI evaluation.");
        await db.SaveChangesAsync(ct);
        queueing.Notify();
    }

    public async Task<int> Handle(EvaluateWaitingBooksCommand c, CancellationToken ct)
    {
        queueing.EnsureConfigured();
        var books = await db.AnswerBooks.Where(b => b.Status == AnswerBookStatus.ReadyForEvaluation && (c.PaperId == null || b.PaperId == c.PaperId)
            && !db.EvaluationRuns.Any(r => r.AnswerBookId == b.Id) && !db.MarkSheets.Any(s => s.AnswerBookId == b.Id && s.Marks.Any())).ToListAsync(ct);
        foreach (var book in books)
        {
            queueing.Queue(book, currentUser.RequireUserId());
            audit.AddFor(book, AuditActions.EvaluationRequested, $"Sent answer book {book.Code} for AI evaluation.");
        }
        await db.SaveChangesAsync(ct);
        queueing.Notify();
        return books.Count;
    }

    public async Task<bool> Handle(EvaluateNextAnswerBookCommand request, CancellationToken ct)
    {
        if (!evaluator.IsConfigured) return false;
        var run = await db.EvaluationRuns.Where(r => r.Status == EvaluationStatus.Queued).OrderBy(r => r.Id).FirstOrDefaultAsync(ct);
        if (run is null) return false;
        (run.Status, run.StartedAt, run.Error) = (EvaluationStatus.Running, Now, null);
        run.Attempts++;
        await db.SaveChangesAsync(ct);

        var book = await db.AnswerBooks.Include(b => b.Pages).ThenInclude(p => p.ScannedFile).FirstAsync(b => b.Id == run.AnswerBookId, ct);
        try
        {
            using var limited = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limited.CancelAfter(Limit);
            var package = await mediator.Send(new GetEvaluationPackageQuery(book.PaperId), ct);
            if (package.Paper.Id != book.PaperVersionId)
                throw new BusinessRuleException("The paper has a newer version than the one this answer book was approved for, so it cannot be evaluated by the AI.");

            var (pages, withheld) = await PreparePagesAsync(book, limited.Token);
            var questions = Questions(package);
            // A book without writing needs no reading: every question is simply unanswered.
            var result = pages.Count == 0 ? new EvaluationResult("No written pages to read", [], [], 0, 0)
                : await evaluator.EvaluateAsync(new EvaluationRequest(package.Title, package.Paper.Instructions, package.Rubric.Instructions, [.. questions.Select(q => q.Question)], pages), limited.Token);
            await SaveAsync(run, book, package, questions, result, pages, withheld, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // The message only: an exception of the service can quote what was sent.
            logger.LogError("Evaluating answer book {AnswerBookId} failed: {Type}", book.Id, ex.GetType().Name);
            db.ClearChanges();
            var failed = await db.EvaluationRuns.Include(r => r.AnswerBook).FirstAsync(r => r.Id == run.Id, ct);
            var message = ex switch
            {
                BusinessRuleException => ex.Message,
                OperationCanceledException => "The evaluation took too long. Start it again.",
                _ => "The evaluation could not be completed. Start it again, or mark the book by hand."
            };
            (failed.Status, failed.Error, failed.CompletedAt) = (EvaluationStatus.Failed, message.Length > 500 ? message[..500] : message, Now);
            audit.AddFor(failed.AnswerBook, AuditActions.EvaluationFailed, $"AI evaluation of answer book {failed.AnswerBook.Code} failed.", new { message });
            await db.SaveChangesAsync(ct);
        }
        return true;
    }

    private async Task<(List<EvaluationPage> Pages, List<int> Withheld)> PreparePagesAsync(AnswerBook book, CancellationToken ct)
    {
        var pages = new List<EvaluationPage>();
        var withheld = new List<int>();
        var files = new Dictionary<int, byte[]>();
        var hasBarcodes = book.Pages.Any(p => p.BarcodeValue is not null);
        foreach (var page in MarkingPages.Answers(book.Pages))
        {
            ct.ThrowIfCancellationRequested();
            if (!files.TryGetValue(page.ScannedFileId, out var content)) files[page.ScannedFileId] = content = await storage.ReadAsync(page.ScannedFile.StorageKey, ct);
            var jpeg = renderer.Render(new ScanPageSource(content, page.ScannedFile.ContentType, page.FilePage), page.RotationDegrees, hasBarcodes);
            if (jpeg is null) withheld.Add(page.ScanSequence);
            else pages.Add(new EvaluationPage(page.ScanSequence, jpeg));
        }
        return (pages, withheld);
    }

    private static List<(int Id, EvaluationQuestion Question)> Questions(EvaluationPackageDto package)
    {
        var rules = package.Rubric.Rows.ToDictionary(r => r.Question.Id, r => r.Rule);
        return [.. package.AnswerKey.Rows.Select((row, i) =>
        {
            var (q, a, rule) = (row.Question, row.Answer, rules.GetValueOrDefault(row.Question.Id));
            var tolerance = rule?.NumericalTolerance is { } t ? rule.ToleranceType == ToleranceType.Percent ? $"{t:0.####}%" : $"{t:0.####}" : null;
            return (q.Id, new EvaluationQuestion($"Q{i + 1}", q.Part, q.Number, q.Text, q.AnswerType, q.MaximumMarks, a?.ModelAnswer, a?.AcceptedAlternatives ?? [], a?.KeyPoints ?? [],
                a?.NumericalAnswer is { } n ? $"{n:0.######} {a.Unit}".Trim() : null, a?.Solution, a?.DiagramRequirements,
                [.. (rule?.Points ?? []).Select(p => new EvaluationCriterion(p.Description, p.Evidence, p.Marks, p.AllowsPartial))],
                string.Join(' ', new[] { rule?.PartialMarkingRules, a?.PartialMarks }.Where(x => x is not null)) is { Length: > 0 } partial ? partial : null,
                rule?.ZeroMarkConditions, rule?.AlternativeMethods ?? [], rule?.CommonMistakes ?? [], tolerance));
        })];
    }

    private async Task SaveAsync(EvaluationRun run, AnswerBook book, EvaluationPackageDto package, List<(int Id, EvaluationQuestion Question)> questions, EvaluationResult result,
        List<EvaluationPage> pages, List<int> withheld, CancellationToken ct)
    {
        var sent = pages.Select(p => p.Number).ToHashSet();
        var poor = book.Pages.Where(p => p.Readability != Readability.Good).Select(p => p.ScanSequence).ToHashSet();
        var unmatched = result.Unmatched.Where(u => sent.Contains(u.Page)).ToList();
        var answers = result.Answers.GroupBy(a => a.Ref).ToDictionary(g => g.Key, g => g.ToList());
        foreach (var (id, question) in questions)
            run.Recommendations.Add(RecommendationRules.Build(id, question, answers.GetValueOrDefault(question.Ref) ?? [], sent, poor, withheld, unmatched.Count > 0));

        (run.AnswerKeyId, run.RubricId, run.PaperVersionId) = (package.AnswerKey.Id, package.Rubric.Id, package.Paper.Id);
        (run.Engine, run.InputTokens, run.OutputTokens) = (result.Engine.Length > 100 ? result.Engine[..100] : result.Engine, result.InputTokens, result.OutputTokens);
        (run.PagesSent, run.PagesWithheld) = ([.. sent.Order()], withheld);
        run.Unmatched = unmatched.Count == 0 ? null : JsonSerializer.Serialize(unmatched, JsonSerializerOptions.Web);
        (run.Status, run.CompletedAt) = (EvaluationStatus.Completed, Now);
        audit.AddFor(book, AuditActions.EvaluationCompleted, $"AI evaluation of answer book {book.Code} finished. The marks are recommendations for the examiner.", new
        {
            run = run.Id, run.Engine, answered = run.Recommendations.Count(r => r.IsAnswered), needsReview = run.Recommendations.Count(r => r.NeedsReview),
            pagesSent = run.PagesSent, pagesWithheld = withheld
        });
        await db.SaveChangesAsync(ct);
    }
}

/// <summary>Which scanned pages can hold answers.</summary>
public static class MarkingPages
{
    /// <summary>Every inside page that is not blank and not a second scan of another page, in scan order.</summary>
    public static IEnumerable<AnswerBookPage> Answers(IEnumerable<AnswerBookPage> pages) => pages
        .Where(p => !p.IsCover && p.Classification is not (PageClassification.Blank or PageClassification.SuspectedDuplicate)).OrderBy(p => p.ScanSequence);
}

/// <summary>Turns what the service answered into a recommendation the rubric allows, and decides what the examiner must look at.</summary>
public static class RecommendationRules
{
    public static MarkRecommendation Build(int questionId, EvaluationQuestion question, IReadOnlyList<EvaluatedAnswer> answers, IReadOnlySet<int> pagesSent, IReadOnlySet<int> poorPages,
        IReadOnlyList<int> withheld, bool hasUnmatched)
    {
        var reasons = new List<string>();
        var answer = answers.Count > 0 ? answers[0] : null;
        if (answer is null || string.IsNullOrWhiteSpace(answer.Transcript))
        {
            if (answer?.ReviewReason.NullIfBlank() is { } note) reasons.Add(note);
            if (withheld.Count > 0) reasons.Add($"No answer was found, but page {string.Join(", ", withheld)} was not read by the AI and may hold it.");
            if (hasUnmatched) reasons.Add("No answer was found, but some writing in the book could not be tied to a question.");
            return Create([.. question.Criteria.Select(c => new CriterionResultDto(c.Description, c.Marks, 0, "Not answered."))], 0, false, [], null, 1, 1, 1);
        }

        if (answers.Count > 1) reasons.Add("The AI returned more than one answer for this question; the first was used.");
        var criteria = new List<CriterionResultDto>();
        for (var i = 0; i < question.Criteria.Count; i++)
        {
            var criterion = question.Criteria[i];
            var given = answer.Criteria.Where(c => c.Criterion == i + 1).ToList();
            if (given.Count == 0) reasons.Add($"The AI gave no mark for \"{Short(criterion.Description)}\".");
            var marks = given.Count == 0 ? 0 : Math.Round(given[0].Marks, 2);
            var allowed = marks < 0 ? 0 : marks > criterion.Marks ? criterion.Marks
                // All or nothing: part of the marks is none of them.
                : !criterion.AllowsPartial && marks < criterion.Marks ? 0 : marks;
            if (allowed != marks) reasons.Add($"The AI suggested {marks:0.##} for \"{Short(criterion.Description)}\", which the rubric does not allow; {allowed:0.##} was used.");
            criteria.Add(new CriterionResultDto(criterion.Description, criterion.Marks, allowed, given.Count == 0 ? "No reason given." : given[0].Reason));
        }
        var pages = answer.Pages.Where(pagesSent.Contains).Distinct().Order().ToList();
        if (pages.Count == 0) reasons.Add("The AI did not say which page the answer is on.");
        if (answer.ReviewReason.NullIfBlank() is { } review) reasons.Add(review);
        if (answer.ReadingNote.NullIfBlank() is { } reading) reasons.Add(reading);
        if (pages.Where(poorPages.Contains).ToList() is { Count: > 0 } faint) reasons.Add($"The writing on page {string.Join(", ", faint)} is faint or blurred.");
        const double reliable = (double)MarkRecommendation.ReliableConfidence;
        if (answer.ReadingConfidence < reliable) reasons.Add("The handwriting was hard to read.");
        if (answer.MappingConfidence < reliable) reasons.Add("It is not certain that this answer belongs to this question.");
        if (answer.MarkingConfidence < reliable) reasons.Add("The AI is not certain of the marks.");
        return Create(criteria, Math.Min(question.MaximumMarks, criteria.Sum(c => c.Marks)), true, pages, answer, answer.ReadingConfidence, answer.MappingConfidence, answer.MarkingConfidence);

        MarkRecommendation Create(List<CriterionResultDto> marks, decimal total, bool answered, List<int> on, EvaluatedAnswer? from, double read, double mapped, double marked)
        {
            var reason = string.Join(' ', reasons.Distinct());
            return new MarkRecommendation
            {
                QuestionId = questionId, IsAnswered = answered, Pages = on, Transcript = from?.Transcript.Trim(), RecommendedMarks = total, MaximumMarks = question.MaximumMarks,
                ReadingConfidence = Confidence(read), MappingConfidence = Confidence(mapped), MarkingConfidence = Confidence(marked),
                Criteria = JsonSerializer.Serialize(marks, JsonSerializerOptions.Web), Reasoning = from?.Reasoning.NullIfBlank(), Feedback = answered ? from?.Feedback.NullIfBlank() : "No answer was found for this question.",
                NeedsReview = reason.Length > 0, ReviewReason = reason.Length == 0 ? null : reason.Length > 1000 ? reason[..1000] : reason
            };
        }
    }

    private static decimal Confidence(double value) => (decimal)Math.Round(double.IsNaN(value) ? 0 : Math.Clamp(value, 0, 1), 3);
    private static string Short(string text) => text.Length > 60 ? text[..60] + "…" : text;
}
