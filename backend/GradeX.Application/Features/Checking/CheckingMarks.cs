using FluentValidation;
using FluentValidation.Results;
using GradeX.Application.Common;
using GradeX.Application.Features.Users;
using GradeX.Application.Security;
using GradeX.Domain.Auditing;
using GradeX.Domain.Checking;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Checking;

// Checking and approval of the AI's marks (user decision, 2026-12-30: "Build approval now"). An Exam Admin checks each question and
// may change its mark with a reason; a Super Admin then approves, which makes the marks final and locked, or sends the answer book
// back. Nobody approves an answer book they worked on. Both screens show the SUB number only, never the roll number or the name.

public sealed record AiMarkDto(int Run, bool Answered, decimal Marks, decimal MaximumMarks, string? Transcript, IReadOnlyList<int> Pages, double ReadingConfidence,
    double MarkingConfidence, string? Reasoning, string? Feedback, string? ReviewReason);
public sealed record CheckedMarkDto(decimal Marks, string? Reason, DateTime CheckedAt, string? CheckedBy);
public sealed record CheckingMarkQuestionDto(int QuestionId, int Sequence, string Part, int? PartAttemptCount, string Number, string Text, decimal MaximumMarks,
    AiMarkDto? Ai, CheckedMarkDto? Checked);
public sealed record SubmissionDecisionDto(SubmissionDecisionType Decision, string? Reason, decimal? Marks, DateTime DecidedAt, string? DecidedBy);
public sealed record CheckingPageRefDto(int Id, int PageNumber);

/// <summary>An answer book as the checker and the approver see it: no roll number, no name, no front page.</summary>
public sealed record SubmissionMarkingDto(int Id, string Number, SubmissionStatus Status, string SubjectCode, string? SubjectName, string? PaperNumber,
    string? Instructions, string Basis, string? AiEngine, IReadOnlyList<CheckingMarkQuestionDto> Questions, IReadOnlyList<CheckingPageRefDto> Pages, decimal AiTotal,
    decimal? CheckedTotal, decimal MaximumMarks, int ToCheck, IReadOnlyList<SubmissionDecisionDto> Decisions, decimal? FinalMarks, DateTime? ApprovedAt, string? ApprovedBy,
    bool CanCheck, bool CanApprove, string? ApprovalBlocker, byte[] RowVersion);

public sealed record ApprovalQueueItemDto(int Id, string Number, string SubjectCode, string? SubjectName, decimal? CheckedTotal, decimal MaximumMarks,
    DateTime? SubmittedAt, string? SubmittedBy);

public sealed record GetSubmissionMarkingQuery(int Id) : IRequest<SubmissionMarkingDto>;
public sealed record GetCheckingApprovalsQuery(string? Search = null, int Page = 1, int PageSize = 10) : IRequest<PagedResult<ApprovalQueueItemDto>>, IPagedQuery;

public sealed record CheckedMarkInput(int QuestionId, decimal Marks, string? Reason);
/// <summary>Saves the checked mark of some or all questions. A mark that differs from the AI's needs a reason.</summary>
public sealed record SaveCheckedMarksCommand(int Id, IReadOnlyList<CheckedMarkInput> Marks, byte[] RowVersion) : IRequest<SubmissionMarkingDto>;
/// <summary>Sends the checked marks to a Super Admin. Every question must be checked.</summary>
public sealed record SubmitCheckedMarksCommand(int Id, byte[] RowVersion) : IRequest<SubmissionMarkingDto>;
/// <summary>Super Admin only: makes the checked marks final and locks the answer book.</summary>
public sealed record ApproveSubmissionCommand(int Id, byte[] RowVersion) : IRequest<SubmissionMarkingDto>;
/// <summary>Super Admin only: sends the answer book back, to correct the checked marks or to be checked by the AI again.</summary>
public sealed record SendBackSubmissionCommand(int Id, bool ForReevaluation, string Reason, byte[] RowVersion) : IRequest<SubmissionMarkingDto>;

internal sealed class GetCheckingApprovalsValidator : AbstractValidator<GetCheckingApprovalsQuery>
{
    public GetCheckingApprovalsValidator() { this.AddPagingRules(); RuleFor(q => q.Search).MaximumLength(100); }
}
internal sealed class SaveCheckedMarksValidator : AbstractValidator<SaveCheckedMarksCommand>
{
    public SaveCheckedMarksValidator()
    {
        RuleFor(c => c.Marks).NotEmpty().Must(m => m is null || m.Select(x => x.QuestionId).Distinct().Count() == m.Count).WithMessage("Each question can be sent once.");
        RuleForEach(c => c.Marks).ChildRules(m =>
        {
            m.RuleFor(x => x.Marks).GreaterThanOrEqualTo(0).Must(v => decimal.Round(v, 2) == v).WithMessage("Use at most two decimals.");
            m.RuleFor(x => x.Reason).MaximumLength(500);
        });
        RuleFor(c => c.RowVersion).NotEmpty();
    }
}
internal sealed class SendBackSubmissionValidator : AbstractValidator<SendBackSubmissionCommand>
{
    public SendBackSubmissionValidator() { RuleFor(c => c.Reason).NotEmpty().WithMessage("Say why the answer book is sent back.").MaximumLength(500); RuleFor(c => c.RowVersion).NotEmpty(); }
}

internal sealed class CheckingMarkHandlers(IApplicationDbContext db, AuditService audit, ICurrentUser currentUser, TimeProvider clock) :
    IRequestHandler<GetSubmissionMarkingQuery, SubmissionMarkingDto>, IRequestHandler<GetCheckingApprovalsQuery, PagedResult<ApprovalQueueItemDto>>,
    IRequestHandler<SaveCheckedMarksCommand, SubmissionMarkingDto>, IRequestHandler<SubmitCheckedMarksCommand, SubmissionMarkingDto>,
    IRequestHandler<ApproveSubmissionCommand, SubmissionMarkingDto>, IRequestHandler<SendBackSubmissionCommand, SubmissionMarkingDto>
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public Task<SubmissionMarkingDto> Handle(GetSubmissionMarkingQuery q, CancellationToken ct) => DetailAsync(q.Id, ct);

    public async Task<PagedResult<ApprovalQueueItemDto>> Handle(GetCheckingApprovalsQuery q, CancellationToken ct)
    {
        var list = db.StudentAnswerSubmissions.AsNoTracking().Where(s => s.Status == SubmissionStatus.AwaitingApproval);
        if (q.Search?.Trim() is { Length: > 0 } search) list = list.Where(s => s.Number.Contains(search) || s.SubjectCode.Contains(search));
        var page = await list.OrderBy(s => s.SubmittedAt).ThenBy(s => s.Id).Select(s => new
        {
            s.Id, s.Number, s.SubjectCode, s.SubjectName, s.QuestionPaperId, s.SubmittedAt, SubmittedBy = db.Users.Where(u => u.Id == s.SubmittedBy).Select(u => u.FullName).FirstOrDefault()
        }).ToPagedResultAsync(q, ct);
        var items = new List<ApprovalQueueItemDto>();
        foreach (var s in page.Items)
        {
            var (_, @checked, maximum) = await TotalsAsync(s.Id, s.QuestionPaperId, ct);
            items.Add(new ApprovalQueueItemDto(s.Id, s.Number, s.SubjectCode, s.SubjectName, @checked, maximum, s.SubmittedAt, s.SubmittedBy));
        }
        return new PagedResult<ApprovalQueueItemDto>(items, page.Page, page.PageSize, page.TotalCount);
    }

    public async Task<SubmissionMarkingDto> Handle(SaveCheckedMarksCommand c, CancellationToken ct)
    {
        var submission = await LoadAsync(c.Id, c.RowVersion, ct);
        if (submission.Status != SubmissionStatus.Marked) throw new BusinessRuleException(StatusMessage(submission));
        var questions = await QuestionsAsync(submission.QuestionPaperId, ct);
        var ai = await LatestAiAsync(submission.Id, ct);
        var existing = await db.SubmissionCheckedMarks.Where(m => m.SubmissionId == submission.Id).ToDictionaryAsync(m => m.QuestionId, ct);
        var problems = new List<ValidationFailure>();
        foreach (var input in c.Marks)
        {
            if (!questions.TryGetValue(input.QuestionId, out var q)) { problems.Add(new($"Q{input.QuestionId}", "This question is not on the paper of this answer book.")); continue; }
            if (input.Marks > q.Marks) problems.Add(new($"Q{q.Sequence}", $"Question {q.Number} carries at most {q.Marks:0.##} marks."));
            var recommended = ai.GetValueOrDefault(q.Id)?.Marks;
            if (recommended != input.Marks && string.IsNullOrWhiteSpace(input.Reason))
                problems.Add(new($"Q{q.Sequence}", $"Question {q.Number}: say why the mark differs from the AI's {recommended ?? 0:0.##}."));
        }
        if (problems.Count > 0) throw new ValidationException(problems);

        foreach (var input in c.Marks)
        {
            var reason = input.Reason.NullIfBlank();
            if (existing.TryGetValue(input.QuestionId, out var mark))
            {
                if (mark.Marks == input.Marks && mark.Reason == reason) continue;
                (mark.Marks, mark.Reason, mark.CheckedAt, mark.CheckedBy) = (input.Marks, reason, Now, currentUser.RequireUserId());
            }
            else db.SubmissionCheckedMarks.Add(new SubmissionCheckedMark
            {
                SubmissionId = submission.Id, QuestionId = input.QuestionId, Marks = input.Marks, Reason = reason, CheckedAt = Now, CheckedBy = currentUser.RequireUserId()
            });
        }
        submission.UpdatedAt = Now;
        audit.AddFor(submission, AuditActions.CheckingMarksChecked, $"Checked the marks of {c.Marks.Count} question{(c.Marks.Count == 1 ? "" : "s")} of {submission.Number}.", new
        {
            marks = c.Marks.Select(m => new { m.QuestionId, m.Marks, ai = ai.GetValueOrDefault(m.QuestionId)?.Marks, m.Reason })
        });
        await db.SaveChangesAsync(ct);
        return await DetailAsync(submission.Id, ct);
    }

    public async Task<SubmissionMarkingDto> Handle(SubmitCheckedMarksCommand c, CancellationToken ct)
    {
        var submission = await LoadAsync(c.Id, c.RowVersion, ct);
        if (submission.Status != SubmissionStatus.Marked) throw new BusinessRuleException(StatusMessage(submission));
        var questions = await QuestionsAsync(submission.QuestionPaperId, ct);
        var checkedIds = await db.SubmissionCheckedMarks.Where(m => m.SubmissionId == submission.Id).Select(m => m.QuestionId).ToListAsync(ct);
        var missing = questions.Values.Where(q => !checkedIds.Contains(q.Id)).OrderBy(q => q.Sequence).Select(q => q.Number).ToList();
        if (missing.Count > 0) throw new BusinessRuleException($"Check every question first. Not checked yet: {string.Join(", ", missing.Take(10))}{(missing.Count > 10 ? "…" : "")}.");
        var (_, total, maximum) = await TotalsAsync(submission.Id, submission.QuestionPaperId, ct);
        (submission.Status, submission.SubmittedAt, submission.SubmittedBy) = (SubmissionStatus.AwaitingApproval, Now, currentUser.RequireUserId());
        audit.AddFor(submission, AuditActions.CheckingSubmitted, $"Sent the checked marks of {submission.Number} for approval ({total:0.##} of {maximum:0.##}).", new { total, maximum });
        await db.SaveChangesAsync(ct);
        return await DetailAsync(submission.Id, ct);
    }

    public async Task<SubmissionMarkingDto> Handle(ApproveSubmissionCommand c, CancellationToken ct)
    {
        var submission = await LoadAsync(c.Id, c.RowVersion, ct);
        if (submission.Status != SubmissionStatus.AwaitingApproval) throw new BusinessRuleException(StatusMessage(submission));
        if (await CheckingRules.ApprovalBlockerAsync(db, submission, currentUser.RequireUserId(), ct) is { } blocker) throw new BusinessRuleException(blocker);
        var (_, total, maximum) = await TotalsAsync(submission.Id, submission.QuestionPaperId, ct);
        db.SubmissionDecisions.Add(new SubmissionDecision
        {
            SubmissionId = submission.Id, Decision = SubmissionDecisionType.Approved, Marks = total, DecidedAt = Now, DecidedBy = currentUser.RequireUserId()
        });
        (submission.Status, submission.ApprovedAt, submission.ApprovedBy, submission.FinalMarks, submission.MaximumMarks) =
            (SubmissionStatus.Approved, Now, currentUser.RequireUserId(), total, maximum);
        audit.AddFor(submission, AuditActions.CheckingApproved, $"Approved the marks of {submission.Number}: {total:0.##} of {maximum:0.##}. They are final.", new { total, maximum });
        await db.SaveChangesAsync(ct);
        return await DetailAsync(submission.Id, ct);
    }

    public async Task<SubmissionMarkingDto> Handle(SendBackSubmissionCommand c, CancellationToken ct)
    {
        var submission = await LoadAsync(c.Id, c.RowVersion, ct);
        if (submission.Status != SubmissionStatus.AwaitingApproval) throw new BusinessRuleException(StatusMessage(submission));
        if (await CheckingRules.ApprovalBlockerAsync(db, submission, currentUser.RequireUserId(), ct) is { } blocker) throw new BusinessRuleException(blocker);
        var (_, total, _) = await TotalsAsync(submission.Id, submission.QuestionPaperId, ct);
        db.SubmissionDecisions.Add(new SubmissionDecision
        {
            SubmissionId = submission.Id, Decision = c.ForReevaluation ? SubmissionDecisionType.SentBackForReevaluation : SubmissionDecisionType.SentBackForCorrection,
            Reason = c.Reason.Trim(), Marks = total, DecidedAt = Now, DecidedBy = currentUser.RequireUserId()
        });
        (submission.SubmittedAt, submission.SubmittedBy) = (null, null);
        if (c.ForReevaluation)
        {
            // The checked marks belong to the AI run they checked; the audit log keeps them. The AI's own marks stay, by run.
            db.SubmissionCheckedMarks.RemoveRange(await db.SubmissionCheckedMarks.Where(m => m.SubmissionId == submission.Id).ToListAsync(ct));
            submission.Status = SubmissionStatus.Draft;
        }
        else submission.Status = SubmissionStatus.Marked;
        audit.AddFor(submission, AuditActions.CheckingSentBack, c.ForReevaluation
            ? $"Sent {submission.Number} back to be checked by the AI again." : $"Sent {submission.Number} back for its marks to be corrected.", new { reason = c.Reason.Trim(), total });
        await db.SaveChangesAsync(ct);
        return await DetailAsync(submission.Id, ct);
    }

    private static string StatusMessage(StudentAnswerSubmission s) => s.Status switch
    {
        SubmissionStatus.Draft or SubmissionStatus.AiFailed => $"{s.Number} has not been marked by the AI yet.",
        SubmissionStatus.Queued or SubmissionStatus.Evaluating => $"{s.Number} is with the AI. Wait until it is marked.",
        SubmissionStatus.Marked => $"{s.Number} is being checked and has not been sent for approval.",
        SubmissionStatus.AwaitingApproval => $"{s.Number} waits for approval, so its marks cannot be changed.",
        SubmissionStatus.Approved => $"The marks of {s.Number} are approved and final.",
        _ => $"{s.Number} was cancelled."
    };

    private async Task<StudentAnswerSubmission> LoadAsync(int id, byte[] rowVersion, CancellationToken ct)
    {
        var submission = await db.StudentAnswerSubmissions.FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw new NotFoundException("Answer book");
        submission.EnsureUnchanged(rowVersion);
        return submission;
    }

    private async Task<Dictionary<int, CheckingQuestion>> QuestionsAsync(int? paperId, CancellationToken ct) => paperId is null ? []
        : await db.CheckingQuestions.AsNoTracking().Where(q => q.CheckingQuestionPaperId == paperId).ToDictionaryAsync(q => q.Id, ct);

    /// <summary>The AI's marks of its latest run, by question.</summary>
    private async Task<Dictionary<int, SubmissionAiMark>> LatestAiAsync(int submissionId, CancellationToken ct)
    {
        var marks = await db.SubmissionAiMarks.AsNoTracking().Where(m => m.SubmissionId == submissionId).ToListAsync(ct);
        var run = marks.Count == 0 ? 0 : marks.Max(m => m.Run);
        return marks.Where(m => m.Run == run).ToDictionary(m => m.QuestionId);
    }

    /// <summary>The AI's total, the checked total (null until every question is checked) and the most the paper can earn.</summary>
    private async Task<(decimal Ai, decimal? Checked, decimal Maximum)> TotalsAsync(int submissionId, int? paperId, CancellationToken ct)
    {
        var questions = await QuestionsAsync(paperId, ct);
        var ai = await LatestAiAsync(submissionId, ct);
        var marks = await db.SubmissionCheckedMarks.AsNoTracking().Where(m => m.SubmissionId == submissionId).ToDictionaryAsync(m => m.QuestionId, m => m.Marks, ct);
        MarkLine Line(CheckingQuestion q, decimal value) => new(q.Part, q.PartAttemptCount, value, q.Marks);
        var aiTotal = CheckingRules.Total(questions.Values.Select(q => Line(q, ai.GetValueOrDefault(q.Id)?.Marks ?? 0)));
        decimal? checkedTotal = questions.Count > 0 && questions.Keys.All(marks.ContainsKey) ? CheckingRules.Total(questions.Values.Select(q => Line(q, marks[q.Id]))).Marks : null;
        return (aiTotal.Marks, checkedTotal, aiTotal.Maximum);
    }

    private async Task<SubmissionMarkingDto> DetailAsync(int id, CancellationToken ct)
    {
        var s = await db.StudentAnswerSubmissions.AsNoTracking().Where(x => x.Id == id).Select(x => new
        {
            Submission = x, Paper = x.QuestionPaper == null ? null : new { x.QuestionPaper.Number, x.QuestionPaper.Instructions },
            ApprovedBy = db.Users.Where(u => u.Id == x.ApprovedBy).Select(u => u.FullName).FirstOrDefault()
        }).FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Answer book");
        var sub = s.Submission;
        var questions = await QuestionsAsync(sub.QuestionPaperId, ct);
        var ai = await LatestAiAsync(id, ct);
        var marks = await db.SubmissionCheckedMarks.AsNoTracking().Where(m => m.SubmissionId == id).Select(m => new
        {
            m.QuestionId, Dto = new CheckedMarkDto(m.Marks, m.Reason, m.CheckedAt, db.Users.Where(u => u.Id == m.CheckedBy).Select(u => u.FullName).FirstOrDefault())
        }).ToDictionaryAsync(m => m.QuestionId, m => m.Dto, ct);
        var decisions = await db.SubmissionDecisions.AsNoTracking().Where(d => d.SubmissionId == id).OrderBy(d => d.Id)
            .Select(d => new SubmissionDecisionDto(d.Decision, d.Reason, d.Marks, d.DecidedAt, db.Users.Where(u => u.Id == d.DecidedBy).Select(u => u.FullName).FirstOrDefault()))
            .ToListAsync(ct);
        var pages = await db.SubmissionPages.AsNoTracking().Where(p => p.SubmissionId == id).OrderBy(p => p.PageNumber).Select(p => new CheckingPageRefDto(p.Id, p.PageNumber)).ToListAsync(ct);
        var (aiTotal, checkedTotal, maximum) = await TotalsAsync(id, sub.QuestionPaperId, ct);
        var rows = questions.Values.OrderBy(q => q.Sequence).Select(q => new CheckingMarkQuestionDto(q.Id, q.Sequence, q.Part, q.PartAttemptCount, q.Number, q.Text, q.Marks,
            ai.GetValueOrDefault(q.Id) is { } a ? new AiMarkDto(a.Run, a.Answered, a.Marks, a.MaximumMarks, a.Transcript,
                [.. (a.Pages ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse)], a.ReadingConfidence, a.MarkingConfidence, a.Reasoning, a.Feedback, a.ReviewReason) : null,
            marks.GetValueOrDefault(q.Id))).ToList();

        var userId = currentUser.RequireUserId();
        var canApproveRole = currentUser.Permissions.Contains(Permissions.EvaluationsApprove);
        var blocker = canApproveRole && sub.Status == SubmissionStatus.AwaitingApproval ? await CheckingRules.ApprovalBlockerAsync(db, sub, userId, ct) : null;
        return new SubmissionMarkingDto(sub.Id, sub.Number, sub.Status, sub.SubjectCode, sub.SubjectName, s.Paper?.Number, s.Paper?.Instructions, CheckingRules.Basis, sub.AiEngine,
            rows, pages, aiTotal, checkedTotal, maximum, sub.Status == SubmissionStatus.Marked ? rows.Count(r => r.Checked is null) : 0, decisions,
            sub.FinalMarks, sub.ApprovedAt, s.ApprovedBy,
            currentUser.Permissions.Contains(Permissions.CheckingMark) && sub.Status == SubmissionStatus.Marked,
            canApproveRole && sub.Status == SubmissionStatus.AwaitingApproval && blocker is null, blocker, sub.RowVersion);
    }
}

public static partial class CheckingRules
{
    /// <summary>
    /// Why a person may not approve or send back an answer book: whoever scanned or saved its front page, uploaded its pages or its
    /// question paper, confirmed the paper, sent it to the AI, checked a mark or sent it for approval. The audit log of the answer book
    /// covers earlier rounds too. Null when the person may decide.
    /// </summary>
    public static async Task<string?> ApprovalBlockerAsync(IApplicationDbContext db, StudentAnswerSubmission s, int userId, CancellationToken ct)
    {
        const string message = "You worked on this answer book, so another Super Admin must approve it.";
        if (s.CreatedBy == userId || s.SentBy == userId || s.SubmittedBy == userId) return message;
        if (await db.FrontPageScans.AnyAsync(f => f.Id == s.FrontPageScanId && (f.CreatedBy == userId || f.SavedBy == userId), ct)) return message;
        if (await db.SubmissionPages.AnyAsync(p => p.SubmissionId == s.Id && p.UploadedBy == userId, ct)) return message;
        if (await db.SubmissionCheckedMarks.AnyAsync(m => m.SubmissionId == s.Id && m.CheckedBy == userId, ct)) return message;
        if (s.QuestionPaperId is { } paper && await db.CheckingQuestionPapers.AnyAsync(p => p.Id == paper && (p.CreatedBy == userId || p.ReadyBy == userId), ct)) return message;
        var id = s.Id.ToString();
        string[] decisions = [AuditActions.CheckingApproved, AuditActions.CheckingSentBack];
        if (await db.AuditLogs.AnyAsync(a => a.EntityType == nameof(StudentAnswerSubmission) && a.EntityId == id && a.ActorUserId == userId && !decisions.Contains(a.Action), ct))
            return message;
        return null;
    }
}
