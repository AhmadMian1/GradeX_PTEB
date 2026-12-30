using GradeX.Application.Common;
using GradeX.Application.Features.Users;
using GradeX.Application.Security;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using GradeX.Domain.Checking;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GradeX.Application.Features.Checking;

/// <summary>Checks the longest waiting answer book with the AI. Returns false when nothing is waiting. Sent by the background worker only.</summary>
public sealed record CheckNextSubmissionCommand : IRequest<bool>;
/// <summary>Puts answer books back in the queue whose checking was cut off by a restart.</summary>
public sealed record RequeueSubmissionsCommand : IRequest;

/// <summary>
/// Has the AI read and mark one answer book of the three-step flow. Only the inside pages leave the server, upright with any barcode
/// painted over, with the questions and their marks: never the front page, the roll number, the name or the answer book's numbers.
/// The subject is the subject code and name. There is no answer key (user decision, 2026-12-30), so every mark is a recommendation a
/// person checks, and is stored apart from the checked and final marks (PBTE rule 10).
/// </summary>
internal sealed class CheckingEvaluationHandlers(IApplicationDbContext db, IDocumentStorage storage, IAnonymousPageRenderer renderer, IAnswerEvaluator evaluator,
    AuditService audit, TimeProvider clock, ILogger<CheckingEvaluationHandlers> logger) :
    IRequestHandler<CheckNextSubmissionCommand, bool>, IRequestHandler<RequeueSubmissionsCommand>
{
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(30);
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task Handle(RequeueSubmissionsCommand request, CancellationToken ct)
    {
        foreach (var s in await db.StudentAnswerSubmissions.Where(s => s.Status == SubmissionStatus.Evaluating).ToListAsync(ct)) s.Status = SubmissionStatus.Queued;
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> Handle(CheckNextSubmissionCommand request, CancellationToken ct)
    {
        if (!evaluator.IsConfigured) return false;
        var submission = await db.StudentAnswerSubmissions.Where(s => s.Status == SubmissionStatus.Queued).OrderBy(s => s.SentAt).ThenBy(s => s.Id).FirstOrDefaultAsync(ct);
        if (submission is null) return false;
        submission.Status = SubmissionStatus.Evaluating;
        submission.Runs++;
        await db.SaveChangesAsync(ct);
        try
        {
            await EvaluateAsync(submission, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // The type only: an exception of the service can quote what was sent.
            logger.LogError("AI checking of submission {SubmissionId} failed: {Type}", submission.Id, ex.GetType().Name);
            db.ClearChanges();
            var failed = await db.StudentAnswerSubmissions.FirstAsync(s => s.Id == submission.Id, ct);
            var message = ex switch
            {
                ServiceBusyException => $"{ex.Message} Send it again later.",
                BusinessRuleException => ex.Message,
                OperationCanceledException => "The AI took too long. Send it again.",
                _ => "The AI checking could not be completed. Send it again."
            };
            (failed.Status, failed.AiError) = (SubmissionStatus.AiFailed, message.Length > 500 ? message[..500] : message);
            audit.AddFor(failed, AuditActions.CheckingEvaluationFailed, $"AI checking of {failed.Number} failed.", new { message });
            await db.SaveChangesAsync(ct);
        }
        return true;
    }

    private async Task EvaluateAsync(StudentAnswerSubmission submission, CancellationToken ct)
    {
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limited.CancelAfter(Limit);
        var paper = await db.CheckingQuestionPapers.AsNoTracking().Include(p => p.Questions).FirstOrDefaultAsync(p => p.Id == submission.QuestionPaperId, ct)
            ?? throw new BusinessRuleException("This answer book has no question paper to be checked against.");
        var questions = paper.Questions.OrderBy(q => q.Sequence).Select(q => (q.Id, Question: CheckingRules.ToEvaluation(q))).ToList();
        var subject = submission.SubjectName is { } name ? $"{submission.SubjectCode} {name}" : submission.SubjectCode;

        var pages = new List<EvaluationPage>();
        var withheld = new List<int>();
        foreach (var page in await db.SubmissionPages.AsNoTracking().Where(p => p.SubmissionId == submission.Id).OrderBy(p => p.PageNumber).ToListAsync(ct))
        {
            limited.Token.ThrowIfCancellationRequested();
            var jpeg = renderer.Render(new ScanPageSource(await storage.ReadAsync(page.StorageKey, ct), "image/jpeg", 1), 0, expectBarcode: false);
            if (jpeg is null) withheld.Add(page.PageNumber);
            else pages.Add(new EvaluationPage(page.PageNumber, jpeg));
        }
        if (pages.Count == 0) throw new BusinessRuleException("None of the pages could be made safe to send: each still showed a barcode or looked like a front page. Check the pages.");

        var reading = await evaluator.ReadAsync(new ReadingRequest(subject, paper.Instructions, [.. questions.Select(q => q.Question)], pages), limited.Token);
        var refs = questions.Select(q => q.Question.Ref).ToHashSet();
        var read = reading.Answers.Where(a => a.Ref is { } r && refs.Contains(r) && !string.IsNullOrWhiteSpace(a.Transcript)).GroupBy(a => a.Ref!).ToDictionary(g => g.Key, g => g.ToList());
        var unmatched = reading.Answers.Where(a => a.Ref is null || !refs.Contains(a.Ref)).SelectMany(a => a.Pages).Distinct().Order().ToList();
        var toMark = read.Select(x => new AnswerToMark(x.Key, [.. x.Value.SelectMany(a => a.Pages).Distinct().Order()],
            string.Join("\n\n[The answer continues elsewhere in the book:]\n\n", x.Value.Select(a => a.Transcript.Trim())),
            string.Join(' ', x.Value.Select(a => a.Note).Where(n => !string.IsNullOrWhiteSpace(n))) is { Length: > 0 } note ? note : null)).ToList();
        var onPages = toMark.SelectMany(a => a.Pages).ToHashSet();
        var marking = toMark.Count == 0 ? new MarkingResult("Nothing to mark", [], 0, 0)
            : await evaluator.MarkAsync(new MarkingRequest(subject, paper.Instructions, [.. questions.Select(q => q.Question)], toMark,
                [.. pages.Where(p => onPages.Contains(p.Number))], WithoutKey: true), limited.Token);
        var marks = marking.Answers.GroupBy(m => m.Ref).ToDictionary(g => g.Key, g => g.First());

        var run = submission.Runs;
        foreach (var (id, question) in questions)
        {
            var answer = toMark.FirstOrDefault(a => a.Ref == question.Ref);
            var pieces = read.GetValueOrDefault(question.Ref) ?? [];
            db.SubmissionAiMarks.Add(CheckingRules.AiMark(submission.Id, run, id, question, answer, pieces, answer is null ? null : marks.GetValueOrDefault(question.Ref),
                withheld, unmatched, Now));
        }
        (submission.Status, submission.EvaluatedAt, submission.AiError) = (SubmissionStatus.Marked, Now, null);
        submission.AiEngine = marking.Engine.StartsWith("Claude") ? Cut(marking.Engine, 100) : Cut(reading.Engine, 100);
        submission.InputTokens += reading.InputTokens + marking.InputTokens;
        submission.OutputTokens += reading.OutputTokens + marking.OutputTokens;
        audit.AddFor(submission, AuditActions.CheckingEvaluated, $"The AI marked {submission.Number} from the questions only. It waits for an Exam Admin to check the marks.", new
        {
            run, submission.AiEngine, answered = toMark.Count, questions = questions.Count, pagesSent = pages.Select(p => p.Number), pagesWithheld = withheld, withoutKey = true
        });
        await db.SaveChangesAsync(ct);
    }

    private static string Cut(string text, int length) => text.Length > length ? text[..length] : text;
}

public static partial class CheckingRules
{
    public const string WholeAnswer = "The whole answer";

    /// <summary>A question as the AI gets it: its text and marks, one criterion worth all of them, and no answer key.</summary>
    public static EvaluationQuestion ToEvaluation(CheckingQuestion q) => new($"Q{q.Sequence}", q.Part, q.Number, q.Text, AnswerType.Long, q.Marks,
        null, [], [], null, null, null, [new EvaluationCriterion(WholeAnswer, null, q.Marks, true)], null, null, [], [], null);

    /// <summary>
    /// What the AI recommends for one question, kept within its marks. Every recommendation says it was made without an answer key,
    /// and why a person should look closer where the AI was unsure (PBTE rule 11).
    /// </summary>
    public static SubmissionAiMark AiMark(int submissionId, int run, int questionId, EvaluationQuestion question, AnswerToMark? answer, IReadOnlyList<ReadResult> pieces,
        MarkResult? mark, IReadOnlyList<int> withheld, IReadOnlyList<int> unmatched, DateTime now)
    {
        var reasons = new List<string> { "Marked without an approved answer key." };
        if (answer is null)
        {
            if (withheld.Count > 0) reasons.Add($"No answer was found, but page {string.Join(", ", withheld)} was not sent to the AI and may hold it.");
            if (unmatched.Count > 0) reasons.Add($"No answer was found, but writing on page {string.Join(", ", unmatched)} could not be tied to a question.");
            return new SubmissionAiMark
            {
                SubmissionId = submissionId, Run = run, QuestionId = questionId, Answered = false, Marks = 0, MaximumMarks = question.MaximumMarks, ReadingConfidence = 1,
                MarkingConfidence = 1, Feedback = "No answer was found for this question.", ReviewReason = Cut(string.Join(' ', reasons), 1000), CreatedAt = now
            };
        }
        var suggested = mark is null ? 0 : Math.Round(mark.Criteria.Sum(c => c.Marks), 2);
        var marks = Math.Clamp(suggested, 0, question.MaximumMarks);
        if (mark is null) reasons.Add("The AI read this answer but did not mark it.");
        else if (marks != suggested) reasons.Add($"The AI suggested {suggested:0.##}, outside 0 to {question.MaximumMarks:0.##}; {marks:0.##} was used.");
        var readingConfidence = pieces.Count == 0 ? 0 : pieces.Min(p => Math.Min(p.ReadingConfidence, p.MappingConfidence));
        if (pieces.Count > 1) reasons.Add("The answer was found in more than one place and joined.");
        if (readingConfidence < Reliable) reasons.Add("The handwriting or the question it answers was not certain.");
        var markingConfidence = mark?.Confidence ?? 0;
        if (markingConfidence < Reliable) reasons.Add("The AI is not certain of the marks.");
        if (!string.IsNullOrWhiteSpace(mark?.ReviewReason)) reasons.Add(mark.ReviewReason.Trim());
        if (!string.IsNullOrWhiteSpace(answer.Note)) reasons.Add(answer.Note.Trim());
        return new SubmissionAiMark
        {
            SubmissionId = submissionId, Run = run, QuestionId = questionId, Answered = true, Marks = marks, MaximumMarks = question.MaximumMarks,
            Transcript = Cut(answer.Transcript, 20_000), Pages = answer.Pages.Count == 0 ? null : Cut(string.Join(",", answer.Pages), 100),
            ReadingConfidence = Confidence(readingConfidence), MarkingConfidence = Confidence(markingConfidence),
            Reasoning = mark?.Reasoning.NullIfBlank() is { } reasoning ? Cut(reasoning, 2000) : null, Feedback = mark?.Feedback.NullIfBlank() is { } feedback ? Cut(feedback, 2000) : null,
            ReviewReason = Cut(string.Join(' ', reasons.Distinct()), 1000), CreatedAt = now
        };
    }

    private static double Confidence(double value) => Math.Round(double.IsNaN(value) ? 0 : Math.Clamp(value, 0, 1), 3);
}
