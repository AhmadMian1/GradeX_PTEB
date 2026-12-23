using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Features.Scanning;
using GradeX.Application.Features.Users;
using GradeX.Application.Security;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using GradeX.Domain.Evaluation;
using GradeX.Domain.Identity;
using GradeX.Domain.Scanning;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Evaluation;

/// <summary>A piece of writing as the AI read it, with the question it counts for now. Doubts: why a person has to look at it.</summary>
public sealed record ReadAnswerDto(int Id, int Sequence, IReadOnlyList<int> Pages, string Transcript, string? CorrectedTranscript, decimal ReadingConfidence, string? Note,
    int? SuggestedQuestionId, decimal MappingConfidence, int? QuestionId, ReadAnswerStatus Status, IReadOnlyList<string> Doubts, string? ReviewedBy, DateTime? ReviewedAt);
public sealed record ReadAnswerChangeDto(int ReadAnswerId, int Sequence, string ChangedBy, DateTime ChangedAt, int? FromQuestionId, int? ToQuestionId, ReadAnswerStatus FromStatus,
    ReadAnswerStatus ToStatus, bool TextChanged, string? Reason);
public sealed record MappingQuestionDto(int Id, string Part, string Number, string Text, decimal MaximumMarks);
public sealed record MappingPageDto(int Number, bool ReadByAi, PageClassification Classification);
/// <summary>
/// The newest AI reading of a book, for checking which question each answer belongs to. Shows the book code only, never the
/// candidate. CanReview: the reading waits for a person and the current user may decide.
/// </summary>
public sealed record AnswerReadingDto(int AnswerBookId, string Code, string SubjectCode, string SubjectName, string PaperType, EvaluationStage Stage, int? ReadingId,
    EvaluationStatus? Status, string? Engine, string? Error, DateTime? CompletedAt, DateTime? SentForMarkingAt, bool CanReview, string? Notice, decimal ReliableConfidence,
    IReadOnlyList<MappingQuestionDto> Questions, IReadOnlyList<MappingPageDto> Pages, IReadOnlyList<ReadAnswerDto> Answers, IReadOnlyList<ReadAnswerChangeDto> History);
public sealed record EvaluationSettingsDto(decimal ReliableConfidence, bool AutoConfirmMappings, string? UpdatedBy, DateTime? UpdatedAt);

public sealed record GetAnswerReadingQuery(int AnswerBookId) : IRequest<AnswerReadingDto>;
/// <summary>An inside page with its barcode covered, for the person checking the reading.</summary>
public sealed record GetReadingPageQuery(int AnswerBookId, int Number) : IRequest<StoredImageDto>;
/// <summary>
/// Settles one piece of writing: Confirmed for a question, Unreadable (with or without a question), NotAnAnswer, or back to
/// NeedsReview. Transcript, when given and different, is kept beside what the AI read.
/// </summary>
public sealed record ReviewReadAnswerCommand(int AnswerBookId, int ReadAnswerId, ReadAnswerStatus Status, int? QuestionId, string? Transcript, string? Reason) : IRequest;
/// <summary>Sends the confirmed answers to be marked by the AI, once nothing waits for a decision.</summary>
public sealed record SendForMarkingCommand(int AnswerBookId) : IRequest;
public sealed record GetEvaluationSettingsQuery : IRequest<EvaluationSettingsDto>;
public sealed record UpdateEvaluationSettingsCommand(decimal ReliableConfidence, bool AutoConfirmMappings) : IRequest;

internal sealed class ReviewReadAnswerValidator : AbstractValidator<ReviewReadAnswerCommand>
{
    public ReviewReadAnswerValidator()
    {
        RuleFor(c => c.Status).IsInEnum();
        RuleFor(c => c.QuestionId).NotNull().When(c => c.Status == ReadAnswerStatus.Confirmed).WithMessage("Choose the question this answer belongs to.");
        RuleFor(c => c.QuestionId).Null().When(c => c.Status == ReadAnswerStatus.NotAnAnswer).WithMessage("Writing that is not an answer belongs to no question.");
        RuleFor(c => c.Transcript).MaximumLength(ReadingRules.MaximumTranscript);
        RuleFor(c => c.Reason).MaximumLength(500);
    }
}

internal sealed class UpdateEvaluationSettingsValidator : AbstractValidator<UpdateEvaluationSettingsCommand>
{
    public UpdateEvaluationSettingsValidator() =>
        RuleFor(c => c.ReliableConfidence).InclusiveBetween(0.5m, 0.99m).WithMessage("Choose a confidence between 50% and 99%.").PrecisionScale(3, 2, true);
}

internal sealed class AnswerMappingHandlers(IApplicationDbContext db, MarkingRules rules, EvaluationQueueing queueing, IDocumentStorage storage, IAnonymousPageRenderer renderer,
    IDocumentInspector inspector, AuditService audit, ICurrentUser currentUser, TimeProvider clock) :
    IRequestHandler<GetAnswerReadingQuery, AnswerReadingDto>, IRequestHandler<GetReadingPageQuery, StoredImageDto>, IRequestHandler<ReviewReadAnswerCommand>,
    IRequestHandler<SendForMarkingCommand>, IRequestHandler<GetEvaluationSettingsQuery, EvaluationSettingsDto>, IRequestHandler<UpdateEvaluationSettingsCommand>
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private async Task<AnswerBook> LoadBookAsync(int id, CancellationToken ct) =>
        await db.AnswerBooks.Include(b => b.Paper).ThenInclude(p => p.Subject).FirstOrDefaultAsync(b => b.Id == id && b.Status == AnswerBookStatus.ReadyForEvaluation, ct)
        ?? throw new NotFoundException("Answer book");

    /// <summary>Why the reading cannot be changed now, or null when it can.</summary>
    private async Task<string?> LockedAsync(AnswerReading? reading, int answerBookId, CancellationToken ct)
    {
        if (reading is null) return "The AI has not read this answer book yet.";
        if (reading.IsActive) return "The AI is reading this answer book now.";
        if (reading.Status == EvaluationStatus.Failed) return "The AI could not read this answer book. Start the evaluation again.";
        if (reading.SentForMarkingAt is not null) return "These answers were sent for marking, so they can no longer be changed. Start the evaluation again to read the book anew.";
        if (await db.MarkSheets.AnyAsync(s => s.AnswerBookId == answerBookId && s.Status != MarkSheetStatus.Rejected && s.Marks.Any(), ct))
            return "Physical Examination Control has started checking this answer book, so its answers can no longer be changed.";
        return null;
    }

    public async Task<AnswerReadingDto> Handle(GetAnswerReadingQuery q, CancellationToken ct)
    {
        var book = await LoadBookAsync(q.AnswerBookId, ct);
        var reading = await db.AnswerReadings.AsNoTracking().Include(r => r.Answers).Where(r => r.AnswerBookId == book.Id).OrderByDescending(r => r.Id).FirstOrDefaultAsync(ct);
        var run = await rules.LatestRunAsync(book.Id, ct);
        var state = await BookStates.With(db, db.AnswerBooks.AsNoTracking().Where(b => b.Id == book.Id)).FirstAsync(ct);
        var settings = await queueing.SettingsAsync(ct);
        var version = await rules.PaperVersionAsync(book.PaperVersionId!.Value, ct);
        var questions = PaperRules.Leaves(version).Select(x => new MappingQuestionDto(x.Id, x.Part.Title, PaperRules.FullNumber(x), x.Text, x.MaximumMarks)).ToList();
        var pages = await db.AnswerBookPages.AsNoTracking().Where(p => p.AnswerBookId == book.Id && !p.IsCover).OrderBy(p => p.ScanSequence)
            .Select(p => new { p.ScanSequence, p.Classification }).ToListAsync(ct);
        var sent = reading?.PagesSent.ToHashSet() ?? [];
        var answers = reading?.Answers.OrderBy(a => a.Sequence).ToList() ?? [];

        var ids = answers.Select(a => a.Id).ToList();
        var changes = await db.ReadAnswerChanges.AsNoTracking().Where(c => ids.Contains(c.ReadAnswerId)).OrderBy(c => c.Id).ToListAsync(ct);
        var people = answers.Select(a => a.ReviewedBy).Concat(changes.Select(c => (int?)c.ChangedBy)).OfType<int>().Distinct().ToList();
        var names = await db.Users.AsNoTracking().Where(u => people.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
        var sequence = answers.ToDictionary(a => a.Id, a => a.Sequence);

        var locked = await LockedAsync(reading, book.Id, ct);
        var canDecide = currentUser.Permissions.Contains(Permissions.EvaluationsRun);
        var stage = EvaluationStages.Of(state);
        var notice = stage == EvaluationStage.MappingReview && locked is null
            ? answers.Count(a => a.Status == ReadAnswerStatus.NeedsReview) is var waiting and > 0
                ? $"{waiting} piece{(waiting == 1 ? "" : "s")} of writing need{(waiting == 1 ? "s" : "")} a decision before the answers can be marked."
                : "Every answer is settled. Send them for marking."
            : locked;
        return new AnswerReadingDto(book.Id, book.Code, book.Paper.Subject.Code, book.Paper.Subject.Name, book.Paper.PaperType, stage, reading?.Id, reading?.Status, reading?.Engine,
            reading?.Error, reading?.CompletedAt, reading?.SentForMarkingAt, canDecide && locked is null, notice, settings.ReliableConfidence, questions,
            [.. pages.Select(p => new MappingPageDto(p.ScanSequence, sent.Contains(p.ScanSequence), p.Classification))],
            [.. answers.Select(a => new ReadAnswerDto(a.Id, a.Sequence, a.Pages, a.Transcript, a.CorrectedTranscript, a.ReadingConfidence, a.Note, a.SuggestedQuestionId,
                a.MappingConfidence, a.QuestionId, a.Status, ReadingRules.Doubts(a, answers, settings.ReliableConfidence),
                a.ReviewedBy is { } by ? names.GetValueOrDefault(by) : null, a.ReviewedAt))],
            [.. changes.Select(c => new ReadAnswerChangeDto(c.ReadAnswerId, sequence[c.ReadAnswerId], names.GetValueOrDefault(c.ChangedBy) ?? "", c.ChangedAt, c.FromQuestionId,
                c.ToQuestionId, c.FromStatus, c.ToStatus, c.TranscriptBefore != c.TranscriptAfter, c.Reason))]);
    }

    public async Task<StoredImageDto> Handle(GetReadingPageQuery q, CancellationToken ct)
    {
        var book = await LoadBookAsync(q.AnswerBookId, ct);
        var page = await db.AnswerBookPages.AsNoTracking().Include(p => p.ScannedFile)
            .FirstOrDefaultAsync(p => p.AnswerBookId == book.Id && p.ScanSequence == q.Number && !p.IsCover, ct) ?? throw new NotFoundException("Page");
        var content = await storage.ReadAsync(page.ScannedFile.StorageKey, ct);
        return renderer.Render(new ScanPageSource(content, page.ScannedFile.ContentType, page.FilePage), page.RotationDegrees, false) is { } jpeg
            ? new StoredImageDto(jpeg, "image/jpeg") : new StoredImageDto(inspector.RenderPage(content, page.ScannedFile.ContentType, page.FilePage), "image/png");
    }

    public async Task Handle(ReviewReadAnswerCommand c, CancellationToken ct)
    {
        var book = await LoadBookAsync(c.AnswerBookId, ct);
        var reading = await db.AnswerReadings.Include(r => r.Answers).Where(r => r.AnswerBookId == book.Id).OrderByDescending(r => r.Id).FirstOrDefaultAsync(ct);
        if (await LockedAsync(reading, book.Id, ct) is { } locked) throw new BusinessRuleException(locked);
        var answer = reading!.Answers.FirstOrDefault(a => a.Id == c.ReadAnswerId) ?? throw new NotFoundException("Answer");
        var version = await rules.PaperVersionAsync(book.PaperVersionId!.Value, ct);
        var question = c.QuestionId is { } id ? PaperRules.Leaves(version).FirstOrDefault(x => x.Id == id)
            ?? throw new BusinessRuleException("Choose a question of this paper that carries marks.") : null;
        var text = c.Transcript.NullIfBlank();
        if (c.Transcript is not null && text is null) throw new BusinessRuleException("The text cannot be empty. Mark the writing as unreadable instead.");
        var corrected = text is null ? answer.CorrectedTranscript : text == answer.Transcript.Trim() ? null : text;
        if (answer.Status == c.Status && answer.QuestionId == question?.Id && answer.CorrectedTranscript == corrected) return;

        var userId = currentUser.RequireUserId();
        db.ReadAnswerChanges.Add(new ReadAnswerChange
        {
            ReadAnswerId = answer.Id, ChangedBy = userId, ChangedAt = Now, FromQuestionId = answer.QuestionId, ToQuestionId = question?.Id, FromStatus = answer.Status, ToStatus = c.Status,
            TranscriptBefore = answer.CorrectedTranscript, TranscriptAfter = corrected, Reason = c.Reason.NullIfBlank()
        });
        var before = new { answer.Status, answer.QuestionId, corrected = answer.CorrectedTranscript is not null };
        (answer.Status, answer.QuestionId, answer.CorrectedTranscript, answer.ReviewedBy, answer.ReviewedAt) = (c.Status, question?.Id, corrected, userId, Now);
        var where = answer.Pages.Count == 0 ? "" : $" on page {string.Join(", ", answer.Pages)}";
        audit.AddFor(book, AuditActions.AnswerReviewed, c.Status switch
        {
            ReadAnswerStatus.Confirmed => $"Tied the writing{where} of answer book {book.Code} to question {PaperRules.FullNumber(question!)}.",
            ReadAnswerStatus.Unreadable => $"Marked the writing{where} of answer book {book.Code} as unreadable, for Physical Examination Control to read.",
            ReadAnswerStatus.NotAnAnswer => $"Decided the writing{where} of answer book {book.Code} is not an answer.",
            _ => $"Flagged the writing{where} of answer book {book.Code} for another look."
        }, new { answer = answer.Id, before, after = new { answer.Status, answer.QuestionId, corrected = corrected is not null }, reason = c.Reason.NullIfBlank() });
        await db.SaveChangesAsync(ct);
    }

    public async Task Handle(SendForMarkingCommand c, CancellationToken ct)
    {
        queueing.EnsureConfigured();
        var book = await LoadBookAsync(c.AnswerBookId, ct);
        var reading = await db.AnswerReadings.Include(r => r.Answers).Where(r => r.AnswerBookId == book.Id).OrderByDescending(r => r.Id).FirstOrDefaultAsync(ct);
        if (await LockedAsync(reading, book.Id, ct) is { } locked) throw new BusinessRuleException(locked);
        var waiting = reading!.Answers.Count(a => a.Status == ReadAnswerStatus.NeedsReview);
        if (waiting > 0) throw new BusinessRuleException($"{waiting} piece{(waiting == 1 ? "" : "s")} of writing still need{(waiting == 1 ? "s" : "")} a decision.");
        if (await db.EvaluationRuns.AnyAsync(r => r.AnswerBookId == book.Id && (r.Status == EvaluationStatus.Queued || r.Status == EvaluationStatus.Running), ct))
            throw new ConflictException("This answer book is already being marked by the AI.");
        queueing.QueueMarking(reading, currentUser.RequireUserId());
        audit.AddFor(book, AuditActions.SentForMarking, $"Sent the checked answers of answer book {book.Code} for AI marking.", new
        {
            reading = reading.Id, confirmed = reading.Answers.Count(a => a.Status == ReadAnswerStatus.Confirmed), reviewed = reading.Answers.Count(a => a.ReviewedBy is not null)
        });
        await db.SaveChangesAsync(ct);
        queueing.Notify();
    }

    public async Task<EvaluationSettingsDto> Handle(GetEvaluationSettingsQuery q, CancellationToken ct)
    {
        var settings = await queueing.SettingsAsync(ct);
        var by = settings.UpdatedBy is { } id ? await db.Users.Where(u => u.Id == id).Select(u => u.FullName).FirstOrDefaultAsync(ct) : null;
        return new EvaluationSettingsDto(settings.ReliableConfidence, settings.AutoConfirmMappings, by, settings.UpdatedAt);
    }

    public async Task Handle(UpdateEvaluationSettingsCommand c, CancellationToken ct)
    {
        var settings = await db.EvaluationSettings.FirstOrDefaultAsync(ct);
        if (settings is null) db.EvaluationSettings.Add(settings = new EvaluationSettings { Id = EvaluationSettings.SingletonId });
        var before = new { settings.ReliableConfidence, settings.AutoConfirmMappings };
        if (before.ReliableConfidence == c.ReliableConfidence && before.AutoConfirmMappings == c.AutoConfirmMappings) return;
        (settings.ReliableConfidence, settings.AutoConfirmMappings, settings.UpdatedBy, settings.UpdatedAt) = (c.ReliableConfidence, c.AutoConfirmMappings, currentUser.RequireUserId(), Now);
        audit.Add(AuditActions.EvaluationSettingsChanged,
            $"Set the reliable confidence of AI results to {c.ReliableConfidence:P0}; certain answers are {(c.AutoConfirmMappings ? "" : "not ")}confirmed by themselves.",
            entityType: nameof(EvaluationSettings), entityId: EvaluationSettings.SingletonId.ToString(), details: new { before, after = new { c.ReliableConfidence, c.AutoConfirmMappings } });
        await db.SaveChangesAsync(ct);
    }
}
