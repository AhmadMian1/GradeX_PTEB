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

/// <summary>Runs the longest waiting AI job: marking first, then reading. Returns false when nothing is due. Sent by the background worker only.</summary>
public sealed record EvaluateNextAnswerBookCommand : IRequest<bool>;
/// <summary>Puts jobs back in the queue that were cut off by a restart.</summary>
public sealed record RequeueInterruptedEvaluationsCommand : IRequest;
/// <summary>Has one handed-over book read by the AI, or read again from the start before marking has started.</summary>
public sealed record RequestEvaluationCommand(int AnswerBookId) : IRequest;
/// <summary>Has every handed-over book read that never was. Returns how many were queued.</summary>
public sealed record EvaluateWaitingBooksCommand(int? PaperId) : IRequest<int>;

/// <summary>How AI jobs are tried again when the service is busy or out of reach.</summary>
public static class EvaluationJobs
{
    public const int MaximumAttempts = 3;
    /// <summary>Two minutes after the first attempt, four after the second.</summary>
    public static TimeSpan RetryDelay(int attempts) => TimeSpan.FromMinutes(Math.Pow(2, Math.Clamp(attempts, 1, 5)));
}

/// <summary>Puts books in the AI queue.</summary>
public sealed class EvaluationQueueing(IApplicationDbContext db, IAnswerEvaluator evaluator, IEvaluationQueue queue, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>On hand-over, when the AI service is set up to run by itself.</summary>
    public void QueueOnHandOver(AnswerBook book)
    {
        if (evaluator.IsConfigured && evaluator.IsAutomatic) QueueReading(book, null);
    }

    public void QueueReading(AnswerBook book, int? userId) => db.AnswerReadings.Add(new AnswerReading
    {
        AnswerBookId = book.Id, PaperVersionId = book.PaperVersionId!.Value, Status = EvaluationStatus.Queued, RequestedBy = userId, RequestedAt = Now
    });

    /// <summary>Sends the confirmed answers of a reading to be marked. userId is null when that happens by itself.</summary>
    public void QueueMarking(AnswerReading reading, int? userId)
    {
        (reading.SentForMarkingAt, reading.SentForMarkingBy) = (Now, userId);
        db.EvaluationRuns.Add(new EvaluationRun
        {
            AnswerBookId = reading.AnswerBookId, Reading = reading, PaperVersionId = reading.PaperVersionId, Status = EvaluationStatus.Queued, RequestedBy = userId, RequestedAt = Now
        });
    }

    public void Notify() => queue.Notify();

    public void EnsureConfigured()
    {
        if (!evaluator.IsConfigured)
            throw new BusinessRuleException("AI evaluation is not set up yet: the server has no API key for it.");
    }

    public async Task<EvaluationSettings> SettingsAsync(CancellationToken ct) =>
        await db.EvaluationSettings.AsNoTracking().FirstOrDefaultAsync(ct) ?? new EvaluationSettings();
}

/// <summary>A criterion of the rubric with the marks recommended for it, as stored.</summary>
public sealed record CriterionResultDto(string Description, decimal MaximumMarks, decimal Marks, string Reason);

/// <summary>
/// The AI jobs of an answer book. Reading: only inside pages with their barcode covered leave the server, with the
/// questions but not their answers. Marking: the confirmed answers with the pages they are on, the approved answer key and
/// rubric. Never the cover, the name, the roll number or the barcode. What comes back is checked here and stored as
/// recommendations only.
/// </summary>
internal sealed class EvaluateAnswerBookHandlers(IApplicationDbContext db, IDocumentStorage storage, IAnonymousPageRenderer renderer, IAnswerEvaluator evaluator,
    EvaluationQueueing queueing, ISender mediator, AuditService audit, ICurrentUser currentUser, TimeProvider clock, ILogger<EvaluateAnswerBookHandlers> logger) :
    IRequestHandler<EvaluateNextAnswerBookCommand, bool>, IRequestHandler<RequeueInterruptedEvaluationsCommand>, IRequestHandler<RequestEvaluationCommand>,
    IRequestHandler<EvaluateWaitingBooksCommand, int>
{
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(30);
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task Handle(RequeueInterruptedEvaluationsCommand request, CancellationToken ct)
    {
        foreach (var job in (await db.AnswerReadings.Where(r => r.Status == EvaluationStatus.Running).ToListAsync(ct)).Cast<IQueuedJob>()
            .Concat(await db.EvaluationRuns.Where(r => r.Status == EvaluationStatus.Running).ToListAsync(ct)))
        {
            if (job.Attempts < EvaluationJobs.MaximumAttempts) { job.Status = EvaluationStatus.Queued; continue; }
            (job.Status, job.Error, job.CompletedAt) = (EvaluationStatus.Failed, "The evaluation was interrupted several times. Start it again.", Now);
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task Handle(RequestEvaluationCommand c, CancellationToken ct)
    {
        queueing.EnsureConfigured();
        var book = await db.AnswerBooks.FirstOrDefaultAsync(b => b.Id == c.AnswerBookId, ct) ?? throw new NotFoundException("Answer book");
        if (book.Status != AnswerBookStatus.ReadyForEvaluation) throw new BusinessRuleException("Only an approved answer book that is ready for evaluation can be evaluated.");
        if (await db.AnswerReadings.AnyAsync(r => r.AnswerBookId == book.Id && (r.Status == EvaluationStatus.Queued || r.Status == EvaluationStatus.Running), ct)
            || await db.EvaluationRuns.AnyAsync(r => r.AnswerBookId == book.Id && (r.Status == EvaluationStatus.Queued || r.Status == EvaluationStatus.Running), ct))
            throw new ConflictException("This answer book is already being evaluated.");
        // New recommendations under a reviewer's hands would change what they have already confirmed.
        if (await db.MarkSheets.AnyAsync(s => s.AnswerBookId == book.Id && s.Status != MarkSheetStatus.Rejected && s.Marks.Any(), ct))
            throw new BusinessRuleException("Physical Examination Control has started checking this answer book, so it cannot be evaluated again.");
        if (await db.MarkSheets.AnyAsync(s => s.AnswerBookId == book.Id && s.Status == MarkSheetStatus.Submitted, ct))
            throw new BusinessRuleException("The marks of this answer book are approved and final.");
        queueing.QueueReading(book, currentUser.RequireUserId());
        audit.AddFor(book, AuditActions.EvaluationRequested, $"Sent answer book {book.Code} for AI evaluation.");
        await db.SaveChangesAsync(ct);
        queueing.Notify();
    }

    public async Task<int> Handle(EvaluateWaitingBooksCommand c, CancellationToken ct)
    {
        queueing.EnsureConfigured();
        var books = await db.AnswerBooks.Where(b => b.Status == AnswerBookStatus.ReadyForEvaluation && (c.PaperId == null || b.PaperId == c.PaperId)
            && !db.AnswerReadings.Any(r => r.AnswerBookId == b.Id) && !db.EvaluationRuns.Any(r => r.AnswerBookId == b.Id)
            && !db.MarkSheets.Any(s => s.AnswerBookId == b.Id)).ToListAsync(ct);
        foreach (var book in books)
        {
            queueing.QueueReading(book, currentUser.RequireUserId());
            audit.AddFor(book, AuditActions.EvaluationRequested, $"Sent answer book {book.Code} for AI evaluation.");
        }
        await db.SaveChangesAsync(ct);
        queueing.Notify();
        return books.Count;
    }

    public async Task<bool> Handle(EvaluateNextAnswerBookCommand request, CancellationToken ct)
    {
        if (!evaluator.IsConfigured) return false;
        var now = Now;
        // Marking first: those books are closest to the examiner.
        var run = await db.EvaluationRuns.Where(r => r.Status == EvaluationStatus.Queued && (r.NotBefore == null || r.NotBefore <= now)).OrderBy(r => r.Id).FirstOrDefaultAsync(ct);
        if (run is not null)
        {
            await StartAsync(run, ct);
            await RunAsync(run.AnswerBookId, ct, book => MarkAsync(run, book, ct), () => db.EvaluationRuns.FirstAsync(r => r.Id == run.Id, ct));
            return true;
        }
        var reading = await db.AnswerReadings.Where(r => r.Status == EvaluationStatus.Queued && (r.NotBefore == null || r.NotBefore <= now)).OrderBy(r => r.Id).FirstOrDefaultAsync(ct);
        if (reading is null) return false;
        await StartAsync(reading, ct);
        await RunAsync(reading.AnswerBookId, ct, book => ReadAsync(reading, book, ct), () => db.AnswerReadings.FirstAsync(r => r.Id == reading.Id, ct));
        return true;
    }

    private async Task StartAsync(IQueuedJob job, CancellationToken ct)
    {
        (job.Status, job.StartedAt, job.Error, job.NotBefore) = (EvaluationStatus.Running, Now, null, null);
        job.Attempts++;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Runs one job. A busy service is tried again later; any other failure ends the job with a message that can be shown.</summary>
    private async Task RunAsync<TJob>(int answerBookId, CancellationToken ct, Func<AnswerBook, Task> work, Func<Task<TJob>> reload) where TJob : IQueuedJob
    {
        var book = await db.AnswerBooks.Include(b => b.Pages).ThenInclude(p => p.ScannedFile).FirstAsync(b => b.Id == answerBookId, ct);
        try
        {
            await work(book);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // The type only: an exception of the service can quote what was sent.
            logger.LogError("AI job for answer book {AnswerBookId} failed: {Type}", answerBookId, ex.GetType().Name);
            db.ClearChanges();
            var job = await reload();
            var failedBook = await db.AnswerBooks.FirstAsync(b => b.Id == answerBookId, ct);
            if (ex is ServiceBusyException && job.Attempts < EvaluationJobs.MaximumAttempts)
            {
                job.Status = EvaluationStatus.Queued;
                job.NotBefore = Now + EvaluationJobs.RetryDelay(job.Attempts);
                job.Error = $"{ex.Message} It is tried again by itself.";
            }
            else
            {
                var message = ex switch
                {
                    ServiceBusyException => $"{ex.Message} Start the evaluation again later.",
                    BusinessRuleException => ex.Message,
                    OperationCanceledException => "The evaluation took too long. Start it again.",
                    _ => "The evaluation could not be completed. Start it again, or mark the book by hand."
                };
                (job.Status, job.Error, job.CompletedAt) = (EvaluationStatus.Failed, message.Length > 500 ? message[..500] : message, Now);
                audit.AddFor(failedBook, AuditActions.EvaluationFailed, $"AI evaluation of answer book {failedBook.Code} failed.", new { step = job is AnswerReading ? "reading" : "marking", message });
            }
            await db.SaveChangesAsync(ct);
        }
    }

    private async Task ReadAsync(AnswerReading reading, AnswerBook book, CancellationToken ct)
    {
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limited.CancelAfter(Limit);
        var package = await mediator.Send(new GetEvaluationPackageQuery(book.PaperId), ct);
        if (package.Paper.Id != book.PaperVersionId)
            throw new BusinessRuleException("The paper has a newer version than the one this answer book was approved for, so it cannot be evaluated by the AI.");

        var (pages, withheld) = await PreparePagesAsync(book, MarkingPages.Answers(book.Pages), limited.Token);
        var questions = Questions(package);
        // A book without writing needs no reading: every question is simply unanswered.
        var result = pages.Count == 0 ? new ReadingResult("No written pages to read", [], 0, 0)
            : await evaluator.ReadAsync(new ReadingRequest(package.Title, package.Paper.Instructions, [.. questions.Select(q => WithoutAnswer(q.Question))], pages), limited.Token);

        var settings = await queueing.SettingsAsync(ct);
        var sent = pages.Select(p => p.Number).ToHashSet();
        foreach (var answer in ReadingRules.Build(result.Answers, questions.ToDictionary(q => q.Question.Ref, q => q.Id), sent, settings)) reading.Answers.Add(answer);
        reading.PaperVersionId = package.Paper.Id;
        (reading.Engine, reading.InputTokens, reading.OutputTokens) = (Short(result.Engine), result.InputTokens, result.OutputTokens);
        (reading.PagesSent, reading.PagesWithheld) = ([.. sent.Order()], withheld);
        (reading.Status, reading.CompletedAt) = (EvaluationStatus.Completed, Now);
        var waiting = reading.Answers.Count(a => a.Status == ReadAnswerStatus.NeedsReview);
        audit.AddFor(book, AuditActions.ReadingCompleted, waiting == 0
            ? $"The AI read answer book {book.Code} and tied every answer to its question."
            : $"The AI read answer book {book.Code}. {waiting} piece{(waiting == 1 ? "" : "s")} of writing must be checked by a person before marking.", new
        {
            reading = reading.Id, reading.Engine, answers = reading.Answers.Count, waiting, pagesSent = reading.PagesSent, pagesWithheld = withheld
        });
        // Nothing uncertain: the answers go on to be marked without anyone having to ask.
        if (waiting == 0 && !await db.MarkSheets.AnyAsync(s => s.AnswerBookId == book.Id && s.Status != MarkSheetStatus.Rejected && s.Marks.Any(), ct)) queueing.QueueMarking(reading, null);
        await db.SaveChangesAsync(ct);
    }

    private async Task MarkAsync(EvaluationRun run, AnswerBook book, CancellationToken ct)
    {
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limited.CancelAfter(Limit);
        var reading = await db.AnswerReadings.Include(r => r.Answers).FirstOrDefaultAsync(r => r.Id == run.ReadingId, ct)
            ?? throw new BusinessRuleException("This evaluation has no reading of the answers. Start it again.");
        var package = await mediator.Send(new GetEvaluationPackageQuery(book.PaperId), ct);
        if (package.Paper.Id != book.PaperVersionId || reading.PaperVersionId != package.Paper.Id)
            throw new BusinessRuleException("The paper changed after this answer book was read. Start the evaluation again.");

        var questions = Questions(package);
        var refs = questions.ToDictionary(q => q.Id, q => q.Question.Ref);
        var confirmed = reading.Answers.Where(a => a.Status == ReadAnswerStatus.Confirmed && a.QuestionId is { } id && refs.ContainsKey(id))
            .GroupBy(a => a.QuestionId!.Value).ToDictionary(g => g.Key, g => g.OrderBy(a => a.Sequence).ToList());
        var toMark = confirmed.Select(x => ReadingRules.Join(refs[x.Key], x.Value)).ToList();
        var onPages = toMark.SelectMany(a => a.Pages).ToHashSet();
        var (pages, _) = await PreparePagesAsync(book, MarkingPages.Answers(book.Pages).Where(p => onPages.Contains(p.ScanSequence)), limited.Token);
        var result = toMark.Count == 0 ? new MarkingResult("Nothing to mark", [], 0, 0)
            : await evaluator.MarkAsync(new MarkingRequest(package.Title, package.Rubric.Instructions, [.. questions.Select(q => q.Question)], toMark, pages), limited.Token);

        var settings = await queueing.SettingsAsync(ct);
        var sent = reading.PagesSent.ToHashSet();
        var poor = book.Pages.Where(p => p.Readability != Readability.Good).Select(p => p.ScanSequence).ToHashSet();
        var unplaced = reading.Answers.Where(a => a.QuestionId is null).ToList();
        var marks = result.Answers.GroupBy(a => a.Ref).ToDictionary(g => g.Key, g => g.First());
        foreach (var (id, question) in questions)
        {
            var pieces = confirmed.GetValueOrDefault(id) ?? [];
            var notes = reading.Answers.Where(a => a.QuestionId == id && a.Status == ReadAnswerStatus.Unreadable)
                .Select(a => $"Writing for this question on page {string.Join(", ", a.Pages)} could not be read by the AI. Read it yourself.").ToList();
            var answer = toMark.FirstOrDefault(a => a.Ref == question.Ref) is { } joined ? ReadingRules.Evaluated(joined, pieces, marks.GetValueOrDefault(joined.Ref)) : null;
            run.Recommendations.Add(RecommendationRules.Build(id, question, answer is null ? [] : [answer], sent, poor, reading.PagesWithheld,
                unplaced.Any(a => a.Status != ReadAnswerStatus.NotAnAnswer), settings.ReliableConfidence, notes));
        }

        (run.AnswerKeyId, run.RubricId, run.PaperVersionId) = (package.AnswerKey.Id, package.Rubric.Id, package.Paper.Id);
        (run.Engine, run.InputTokens, run.OutputTokens) = (Short(result.Engine), result.InputTokens, result.OutputTokens);
        (run.PagesSent, run.PagesWithheld) = (reading.PagesSent, reading.PagesWithheld);
        // The examiner sees writing that counts for no question, with what was decided about it.
        run.Unmatched = unplaced.Count == 0 ? null : JsonSerializer.Serialize(unplaced.Select(a => new UnmatchedDto(a.Pages.FirstOrDefault(), a.Text, a.Status switch
        {
            ReadAnswerStatus.NotAnAnswer => "A reviewer decided this is not an answer.",
            ReadAnswerStatus.Unreadable => "Could not be read.",
            _ => a.Note ?? "Not tied to a question."
        })), JsonSerializerOptions.Web);
        run.CheckProblems = await EvaluationChecks.FindAsync(db, book, reading, run, ct);
        run.ChecksPassed = run.CheckProblems.Count == 0;
        (run.Status, run.CompletedAt) = (EvaluationStatus.Completed, Now);
        audit.AddFor(book, AuditActions.EvaluationCompleted, run.ChecksPassed
            ? $"AI evaluation of answer book {book.Code} finished and passed the automated checks. It waits for Physical Examination Control."
            : $"AI evaluation of answer book {book.Code} finished. The automated checks found {run.CheckProblems.Count} problem(s) to correct or accept.", new
        {
            problems = run.CheckProblems,
            run = run.Id, reading = reading.Id, run.Engine, answered = run.Recommendations.Count(r => r.IsAnswered), needsReview = run.Recommendations.Count(r => r.NeedsReview)
        });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The question alone: the reader is never given the answer key or the rubric.</summary>
    private static EvaluationQuestion WithoutAnswer(EvaluationQuestion q) =>
        new(q.Ref, q.Part, q.Number, q.Text, q.AnswerType, q.MaximumMarks, null, [], [], null, null, null, [], null, null, [], [], null);

    private static string Short(string engine) => engine.Length > 100 ? engine[..100] : engine;

    private async Task<(List<EvaluationPage> Pages, List<int> Withheld)> PreparePagesAsync(AnswerBook book, IEnumerable<AnswerBookPage> answerPages, CancellationToken ct)
    {
        var pages = new List<EvaluationPage>();
        var withheld = new List<int>();
        var files = new Dictionary<int, byte[]>();
        var hasBarcodes = book.Pages.Any(p => p.BarcodeValue is not null);
        foreach (var page in answerPages)
        {
            ct.ThrowIfCancellationRequested();
            if (!files.TryGetValue(page.ScannedFileId, out var content)) files[page.ScannedFileId] = content = await storage.ReadAsync(page.ScannedFile.StorageKey, ct);
            var jpeg = renderer.Render(new ScanPageSource(content, page.ScannedFile.ContentType, page.FilePage), page.RotationDegrees, hasBarcodes);
            if (jpeg is null) withheld.Add(page.ScanSequence);
            else pages.Add(new EvaluationPage(page.ScanSequence, jpeg));
        }
        return (pages, withheld);
    }

    /// <summary>The questions with their approved answers and rubric, in paper order. Ref is what the AI refers to each by.</summary>
    internal static List<(int Id, EvaluationQuestion Question)> Questions(EvaluationPackageDto package)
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
}

/// <summary>Which scanned pages can hold answers.</summary>
public static class MarkingPages
{
    /// <summary>Every inside page that is not blank and not a second scan of another page, in scan order.</summary>
    public static IEnumerable<AnswerBookPage> Answers(IEnumerable<AnswerBookPage> pages) => pages
        .Where(p => !p.IsCover && p.Classification is not (PageClassification.Blank or PageClassification.SuspectedDuplicate)).OrderBy(p => p.ScanSequence);
}

/// <summary>Turns what the AI read into answers a person can check, and decides which of them need a person.</summary>
public static class ReadingRules
{
    public const int MaximumTranscript = 20_000;

    /// <summary>
    /// An answer is confirmed by itself only when automatic confirmation is on, the AI is sure of both the writing and the
    /// question, the question exists, the writing is on a page that was read, and no other writing is tied to the same question.
    /// </summary>
    public static List<ReadAnswer> Build(IReadOnlyList<ReadResult> results, IReadOnlyDictionary<string, int> questionIds, IReadOnlySet<int> pagesSent, EvaluationSettings settings)
    {
        var answers = results.Select((r, i) =>
        {
            var question = r.Ref is { } key && questionIds.TryGetValue(key, out var id) ? id : (int?)null;
            return new ReadAnswer
            {
                Sequence = i + 1, Pages = [.. r.Pages.Where(pagesSent.Contains).Distinct().Order()], Transcript = Cut(r.Transcript.Trim(), MaximumTranscript),
                ReadingConfidence = Confidence(r.ReadingConfidence), Note = r.Note.NullIfBlank() is { } note ? Cut(note, 1000) : null,
                SuggestedQuestionId = question, QuestionId = question, MappingConfidence = question is null ? 0 : Confidence(r.MappingConfidence)
            };
        }).ToList();
        var shared = answers.Where(a => a.SuggestedQuestionId is not null).GroupBy(a => a.SuggestedQuestionId).Where(g => g.Count() > 1).SelectMany(g => g).ToHashSet();
        foreach (var a in answers)
            a.Status = settings.AutoConfirmMappings && a.SuggestedQuestionId is not null && !shared.Contains(a) && a.Pages.Count > 0
                && a.ReadingConfidence >= settings.ReliableConfidence && a.MappingConfidence >= settings.ReliableConfidence ? ReadAnswerStatus.Confirmed : ReadAnswerStatus.NeedsReview;
        return answers;
    }

    /// <summary>Why a person has to look at a piece of writing, in plain words; empty when nothing is uncertain.</summary>
    public static List<string> Doubts(ReadAnswer answer, IEnumerable<ReadAnswer> all, decimal reliable)
    {
        var doubts = new List<string>();
        if (answer.SuggestedQuestionId is null) doubts.Add("The AI could not tie it to a question.");
        else if (answer.MappingConfidence < reliable) doubts.Add($"The AI is not sure of the question ({answer.MappingConfidence:P0}).");
        if (answer.ReadingConfidence < reliable) doubts.Add($"The handwriting was hard to read ({answer.ReadingConfidence:P0}).");
        if (answer.SuggestedQuestionId is { } q && all.Count(a => a.SuggestedQuestionId == q) > 1) doubts.Add("Other writing is tied to the same question.");
        if (answer.Pages.Count == 0) doubts.Add("The AI did not say which page it is on.");
        return doubts;
    }

    /// <summary>All writing tied to one question, joined in book order for marking.</summary>
    public static AnswerToMark Join(string questionRef, IReadOnlyList<ReadAnswer> pieces) => new(questionRef, [.. pieces.SelectMany(p => p.Pages).Distinct().Order()],
        string.Join("\n\n[The answer continues elsewhere in the book:]\n\n", pieces.Select(p => p.Text)),
        string.Join(' ', pieces.Select(p => p.Note).Where(n => n is not null)) is { Length: > 0 } note ? note : null);

    /// <summary>A marked answer with what is known of its reading. Writing a person confirmed no longer carries the AI's doubts.</summary>
    public static EvaluatedAnswer Evaluated(AnswerToMark answer, IReadOnlyList<ReadAnswer> pieces, MarkResult? mark) => new(answer.Ref, answer.Pages, answer.Transcript,
        (double)pieces.Min(p => p.ReadingConfidence), (double)pieces.Min(p => p.MappingConfidence), answer.Note,
        mark?.Criteria ?? [], mark?.Confidence ?? 0, mark?.Reasoning ?? "", mark?.Feedback ?? "", mark is null ? "The AI read this answer but did not mark it." : mark.ReviewReason,
        pieces.All(p => p.ReviewedBy is not null));

    private static decimal Confidence(double value) => (decimal)Math.Round(double.IsNaN(value) ? 0 : Math.Clamp(value, 0, 1), 3);
    private static string Cut(string text, int length) => text.Length > length ? text[..length] : text;
}

/// <summary>
/// The checks a marked book must pass before it goes to Physical Examination Control. Each problem is a sentence for the
/// person who corrects or accepts it. Marks the AI was unsure of are not problems: the reviewer sees them flagged.
/// </summary>
public static class EvaluationChecks
{
    private static readonly ExceptionType[] PageProblems =
        [ExceptionType.IncompleteBooklet, ExceptionType.PageOrder, ExceptionType.DuplicatePage, ExceptionType.DamagedPage, ExceptionType.UnreadablePage, ExceptionType.UncertainPage];

    public static async Task<List<string>> FindAsync(IApplicationDbContext db, AnswerBook book, AnswerReading reading, EvaluationRun run, CancellationToken ct)
    {
        var problems = new List<string>();
        foreach (var page in run.PagesWithheld)
            problems.Add($"Page {page} was not read by the AI, because its barcode could not be covered.");
        foreach (var answer in reading.Answers.Where(a => a.Status == ReadAnswerStatus.Unreadable).OrderBy(a => a.Sequence))
            problems.Add($"The writing on page {string.Join(", ", answer.Pages)} could not be read by the AI.");
        var accepted = await db.BookletExceptions.AsNoTracking()
            .Where(x => x.AnswerBookId == book.Id && x.Resolution == ExceptionResolution.Accepted && PageProblems.Contains(x.Type)).Select(x => x.Description).ToListAsync(ct);
        problems.AddRange(accepted.Select(d => $"Accepted at scanning: {d}"));
        return [.. problems.Take(30).Select(p => p.Length > 120 ? p[..120] : p)];
    }
}

/// <summary>Turns what the service answered into a recommendation the rubric allows, and decides what the examiner must look at.</summary>
public static class RecommendationRules
{
    public static MarkRecommendation Build(int questionId, EvaluationQuestion question, IReadOnlyList<EvaluatedAnswer> answers, IReadOnlySet<int> pagesSent, IReadOnlySet<int> poorPages,
        IReadOnlyList<int> withheld, bool hasUnmatched, decimal reliableConfidence = EvaluationSettings.DefaultReliableConfidence, IReadOnlyList<string>? notes = null)
    {
        var reasons = new List<string>(notes ?? []);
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
        var reliable = (double)reliableConfidence;
        if (!answer.CheckedByPerson && answer.ReadingConfidence < reliable) reasons.Add("The handwriting was hard to read.");
        if (!answer.CheckedByPerson && answer.MappingConfidence < reliable) reasons.Add("It is not certain that this answer belongs to this question.");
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
