using FluentValidation;
using GradeX.Application.Common;
using GradeX.Domain.Academics;
using GradeX.Domain.Evaluation;
using GradeX.Domain.Identity;
using GradeX.Domain.Scanning;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Evaluation;

/// <summary>
/// Where a handed-over book stands. Reading: the AI is reading it, or will. MappingReview: read, waiting for a person to
/// confirm which question some answers belong to. AiMarking: the confirmed answers are being marked. Failed: the last AI
/// job failed. NeedsCorrection: marked, but the automated checks found something a person must correct or accept.
/// AwaitingApproval: waiting for Physical Examination Control. UnderReview: a reviewer has started. Returned: rejected by
/// Physical Examination Control and not evaluated again since. Approved: the marks are final.
/// </summary>
public enum EvaluationStage { NotEvaluated, Reading, MappingReview, AiMarking, Failed, NeedsCorrection, AwaitingApproval, UnderReview, Returned, Approved }

public static class EvaluationStages
{
    /// <summary>
    /// sheet: the open (not rejected) check. returned: rejected after the newest reading was requested. runIsCurrent: there is
    /// a marking run made from the newest reading. checksOk: that run passed its automated checks, or a person accepted them.
    /// </summary>
    public static EvaluationStage Of(MarkSheetStatus? sheet, bool returned, EvaluationStatus? reading, EvaluationStatus? run, bool runIsCurrent, bool checksOk) =>
        (sheet, reading, run) switch
        {
            (MarkSheetStatus.Submitted, _, _) => EvaluationStage.Approved,
            (MarkSheetStatus.InProgress, _, _) => EvaluationStage.UnderReview,
            _ when returned => EvaluationStage.Returned,
            _ when runIsCurrent => run switch
            {
                EvaluationStatus.Completed => checksOk ? EvaluationStage.AwaitingApproval : EvaluationStage.NeedsCorrection,
                EvaluationStatus.Failed => EvaluationStage.Failed,
                _ => EvaluationStage.AiMarking
            },
            (_, null, _) => EvaluationStage.NotEvaluated,
            (_, EvaluationStatus.Completed, _) => EvaluationStage.MappingReview,
            (_, EvaluationStatus.Failed, _) => EvaluationStage.Failed,
            _ => EvaluationStage.Reading
        };

    public static EvaluationStage Of(BookStateRow x) =>
        Of(x.Sheet?.Status, x.Returned, x.Reading?.Status, x.Run?.Status, x.RunIsCurrent, x.ChecksOk);
}

/// <summary>A book with its newest reading and run, its open check and when it was last rejected.</summary>
public sealed class BookStateRow
{
    public required AnswerBook Book { get; init; }
    public AnswerReading? Reading { get; init; }
    public EvaluationRun? Run { get; init; }
    public MarkSheet? Sheet { get; init; }
    public DateTime? RejectedAt { get; init; }
    public bool RunIsCurrent { get; init; }
    public bool Returned { get; init; }
    public bool ChecksOk { get; init; }
}

public static class BookStates
{
    /// <summary>Adds what the stage of each book depends on, in one query.</summary>
    public static IQueryable<BookStateRow> With(IApplicationDbContext db, IQueryable<AnswerBook> books) => books.Select(b => new
    {
        Book = b,
        Reading = db.AnswerReadings.Where(r => r.AnswerBookId == b.Id).OrderByDescending(r => r.Id).FirstOrDefault(),
        Run = db.EvaluationRuns.Where(r => r.AnswerBookId == b.Id).OrderByDescending(r => r.Id).FirstOrDefault(),
        Sheet = db.MarkSheets.FirstOrDefault(s => s.AnswerBookId == b.Id && s.Status != MarkSheetStatus.Rejected),
        RejectedAt = db.MarkSheets.Where(s => s.AnswerBookId == b.Id && s.Status == MarkSheetStatus.Rejected).Max(s => s.SubmittedAt)
    }).Select(x => new BookStateRow
    {
        Book = x.Book, Reading = x.Reading, Run = x.Run, Sheet = x.Sheet, RejectedAt = x.RejectedAt,
        RunIsCurrent = x.Run != null && (x.Reading == null || x.Run.ReadingId == x.Reading.Id),
        Returned = x.RejectedAt != null && (x.Reading == null || x.Reading.RequestedAt < x.RejectedAt),
        ChecksOk = x.Run != null && (x.Run.ChecksPassed || x.Run.ChecksAcceptedAt != null)
    });

    public static IQueryable<BookStateRow> At(this IQueryable<BookStateRow> rows, EvaluationStage stage) => stage switch
    {
        EvaluationStage.Approved => rows.Where(x => x.Sheet!.Status == MarkSheetStatus.Submitted),
        EvaluationStage.UnderReview => rows.Where(x => x.Sheet!.Status == MarkSheetStatus.InProgress),
        EvaluationStage.Returned => rows.Where(x => x.Sheet == null && x.Returned),
        _ => Open(rows).Where(stage switch
        {
            EvaluationStage.NotEvaluated => x => x.Run == null && x.Reading == null,
            EvaluationStage.Reading => x => !x.RunIsCurrent && (x.Reading!.Status == EvaluationStatus.Queued || x.Reading.Status == EvaluationStatus.Running),
            EvaluationStage.MappingReview => x => !x.RunIsCurrent && x.Reading!.Status == EvaluationStatus.Completed,
            EvaluationStage.AiMarking => x => x.RunIsCurrent && (x.Run!.Status == EvaluationStatus.Queued || x.Run.Status == EvaluationStatus.Running),
            EvaluationStage.Failed => x => x.RunIsCurrent ? x.Run!.Status == EvaluationStatus.Failed : x.Reading!.Status == EvaluationStatus.Failed,
            EvaluationStage.NeedsCorrection => x => x.RunIsCurrent && x.Run!.Status == EvaluationStatus.Completed && !x.ChecksOk,
            _ => x => x.RunIsCurrent && x.Run!.Status == EvaluationStatus.Completed && x.ChecksOk
        })
    };

    private static IQueryable<BookStateRow> Open(IQueryable<BookStateRow> rows) => rows.Where(x => x.Sheet == null && !x.Returned);
}

public sealed record StageCountDto(EvaluationStage Stage, int Count);

/// <summary>RollNumber and Candidate are filled only for users who may see candidates.</summary>
public sealed record EvaluationListItemDto(int AnswerBookId, string Code, string? RollNumber, string? Candidate, string ExaminationCode, string SubjectCode, string SubjectName, string PaperType,
    EvaluationStage Stage, string? Error, int NeedsReview, int AnswersToCheck, int Problems, string? Reviewer, int Marked, int Questions, decimal? TotalMarks, decimal MaximumMarks, DateTime? CompletedAt);
/// <summary>Configured: the server has an API key. Stages: how many handed-over books stand at each stage.</summary>
public sealed record EvaluationServiceDto(bool Configured, bool Automatic, decimal ReliableConfidence, IReadOnlyList<StageCountDto> Stages);

/// <summary>One question in the report: what the student wrote, what the AI recommended and the final mark.</summary>
public sealed record ReportQuestionDto(int Id, string Number, string Text, decimal MaximumMarks, RecommendationDto? Recommendation, ExaminerMarkDto? Mark);
public sealed record ReportPartDto(string Title, string AttemptRule, decimal MaximumMarks, decimal? Marks, IReadOnlyList<ReportQuestionDto> Questions);
/// <summary>
/// The evaluation of one student's answer book. TotalMarks is set once Physical Examination Control has approved; until
/// then only the AI total is known. Problems: what the automated checks found. Passed is null while there is no total, or
/// when the subject has marks outside this paper.
/// </summary>
public sealed record EvaluationReportDto(int AnswerBookId, string Code, string? BarcodeSerial, string? RollNumber, string? Candidate, string? RegistrationNumber, string? Technology,
    string ExaminationCode, string ExaminationName, string SubjectCode, string SubjectName, string PaperType, DateOnly? ExamDate, int PageCount, int WrittenPages, int BlankPages,
    EvaluationStage Stage, string? Error, int AnswersToCheck, string? Engine, DateTime? EvaluatedAt, IReadOnlyList<int> PagesSent, IReadOnlyList<int> PagesWithheld, decimal? RecommendedTotal,
    decimal? TotalMarks, decimal MaximumMarks, decimal? PassingMarks, bool? Passed, string? Reviewer, string? ApprovedBy, DateTime? SubmittedAt, string? Comment,
    IReadOnlyList<string> Problems, string? ChecksAcceptedBy, string? ChecksNote, RejectionDto? LastRejection,
    IReadOnlyList<ReportPartDto> Parts, IReadOnlyList<UnmatchedDto> Unmatched);
/// <summary>The newest rejection by Physical Examination Control, kept even after the book is evaluated again.</summary>
public sealed record RejectionDto(string Reviewer, DateTime At, string Reason);

public sealed record GetEvaluationsQuery(string? Search = null, int? ExaminationId = null, int? PaperId = null, EvaluationStage? Stage = null, int Page = 1, int PageSize = 10)
    : IRequest<PagedResult<EvaluationListItemDto>>, IPagedQuery;
public sealed record GetEvaluationServiceQuery(int? ExaminationId = null, int? PaperId = null) : IRequest<EvaluationServiceDto>;
public sealed record GetEvaluationReportQuery(int AnswerBookId) : IRequest<EvaluationReportDto>;

internal sealed class GetEvaluationsValidator : AbstractValidator<GetEvaluationsQuery>
{
    public GetEvaluationsValidator() { this.AddPagingRules(); RuleFor(q => q.Search).MaximumLength(100); RuleFor(q => q.Stage).IsInEnum(); }
}

internal sealed class EvaluationQueries(IApplicationDbContext db, MarkingRules rules, IAnswerEvaluator evaluator, EvaluationQueueing queueing, ICurrentUser currentUser) :
    IRequestHandler<GetEvaluationsQuery, PagedResult<EvaluationListItemDto>>, IRequestHandler<GetEvaluationServiceQuery, EvaluationServiceDto>,
    IRequestHandler<GetEvaluationReportQuery, EvaluationReportDto>
{
    private bool SeesCandidates => currentUser.Permissions.Contains(Permissions.CandidatesView);

    public async Task<PagedResult<EvaluationListItemDto>> Handle(GetEvaluationsQuery q, CancellationToken ct)
    {
        var sees = SeesCandidates;
        var books = db.AnswerBooks.AsNoTracking().Where(b => b.Status == AnswerBookStatus.ReadyForEvaluation);
        if (q.ExaminationId is { } examinationId) books = books.Where(b => b.ExaminationId == examinationId);
        if (q.PaperId is { } paperId) books = books.Where(b => b.PaperId == paperId);
        if (q.Search?.Trim() is { Length: > 0 } search)
            books = books.Where(b => b.Code.Contains(search) || b.Paper.Subject.Code.Contains(search) || b.Paper.Subject.Name.Contains(search)
                || sees && (b.RollNumber!.Contains(search) || b.Candidate!.FullName.Contains(search)));
        var rows = BookStates.With(db, books);
        if (q.Stage is { } stage) rows = rows.At(stage);
        var page = await rows.OrderByDescending(x => x.Book.ReadyAt).ThenByDescending(x => x.Book.Id).Select(x => new
        {
            Row = x, x.Book.Id, x.Book.Code, x.Book.RollNumber, Name = x.Book.Candidate!.FullName, Examination = x.Book.Batch.Examination.Code, Subject = x.Book.Paper.Subject.Code,
            SubjectName = x.Book.Paper.Subject.Name, x.Book.Paper.PaperType,
            ToCheck = db.ReadAnswers.Count(a => a.ReadingId == x.Reading!.Id && a.Status == ReadAnswerStatus.NeedsReview),
            Review = db.MarkRecommendations.Count(r => r.RunId == x.Run!.Id && r.NeedsReview), Reviewer = x.Sheet!.Reviewer.FullName,
            Marked = (int?)x.Sheet.Marks.Count ?? 0, Questions = db.Questions.Count(question => question.Part.PaperVersionId == x.Book.PaperVersionId && !question.Children.Any()),
            Maximum = x.Book.PaperVersion!.TotalMarks
        }).ToPagedResultAsync(q, ct);
        return new PagedResult<EvaluationListItemDto>([.. page.Items.Select(x =>
        {
            var stage = EvaluationStages.Of(x.Row);
            return new EvaluationListItemDto(x.Id, x.Code, sees ? x.RollNumber : null, sees ? x.Name : null, x.Examination, x.Subject, x.SubjectName, x.PaperType, stage,
                stage == EvaluationStage.Failed ? x.Row.RunIsCurrent ? x.Row.Run!.Error : x.Row.Reading!.Error : null, x.Row.RunIsCurrent ? x.Review : 0,
                stage == EvaluationStage.MappingReview ? x.ToCheck : 0, stage == EvaluationStage.NeedsCorrection ? x.Row.Run!.CheckProblems.Count : 0,
                x.Reviewer, x.Marked, x.Questions, x.Row.Sheet?.TotalMarks, x.Maximum, x.Row.Run?.CompletedAt);
        })], page.Page, page.PageSize, page.TotalCount);
    }

    public async Task<EvaluationServiceDto> Handle(GetEvaluationServiceQuery q, CancellationToken ct)
    {
        var books = db.AnswerBooks.AsNoTracking().Where(b => b.Status == AnswerBookStatus.ReadyForEvaluation);
        if (q.ExaminationId is { } examinationId) books = books.Where(b => b.ExaminationId == examinationId);
        if (q.PaperId is { } paperId) books = books.Where(b => b.PaperId == paperId);
        var states = await BookStates.With(db, books).Select(x => new
        {
            Sheet = (MarkSheetStatus?)x.Sheet!.Status, x.Returned, Reading = (EvaluationStatus?)x.Reading!.Status, Run = (EvaluationStatus?)x.Run!.Status, x.RunIsCurrent, x.ChecksOk
        }).GroupBy(x => x).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var counts = states.GroupBy(s => EvaluationStages.Of(s.Key.Sheet, s.Key.Returned, s.Key.Reading, s.Key.Run, s.Key.RunIsCurrent, s.Key.ChecksOk))
            .ToDictionary(g => g.Key, g => g.Sum(s => s.Count));
        var settings = await queueing.SettingsAsync(ct);
        return new EvaluationServiceDto(evaluator.IsConfigured, evaluator.IsAutomatic, settings.ReliableConfidence,
            [.. Enum.GetValues<EvaluationStage>().Select(stage => new StageCountDto(stage, counts.GetValueOrDefault(stage)))]);
    }

    public async Task<EvaluationReportDto> Handle(GetEvaluationReportQuery q, CancellationToken ct)
    {
        var book = await db.AnswerBooks.AsNoTracking().Include(b => b.Paper).ThenInclude(p => p.Subject).Include(b => b.Paper.Examination).Include(b => b.Candidate)
            .Include(b => b.Registration).ThenInclude(r => r!.Technology).Include(b => b.RegistrationSubject).ThenInclude(s => s!.ExaminationSubject)
            .FirstOrDefaultAsync(b => b.Id == q.AnswerBookId && b.Status == AnswerBookStatus.ReadyForEvaluation, ct) ?? throw new NotFoundException("The evaluation of this answer book");
        var run = await rules.LatestRunAsync(book.Id, ct);
        var reading = await db.AnswerReadings.AsNoTracking().Where(r => r.AnswerBookId == book.Id).OrderByDescending(r => r.Id)
            .Select(r => new { r.Id, r.Status, r.Error, r.RequestedAt, ToCheck = r.Answers.Count(a => a.Status == ReadAnswerStatus.NeedsReview) }).FirstOrDefaultAsync(ct);
        var runIsCurrent = run is not null && (reading is null || run.ReadingId == reading.Id);
        var sheets = await db.MarkSheets.AsNoTracking().Include(s => s.Marks).Include(s => s.Reviewer).Include(s => s.Decider)
            .Where(s => s.AnswerBookId == book.Id).OrderByDescending(s => s.Id).ToListAsync(ct);
        var sheet = sheets.FirstOrDefault(s => s.Status != MarkSheetStatus.Rejected);
        var rejected = sheets.FirstOrDefault(s => s.Status == MarkSheetStatus.Rejected);
        var returned = rejected is not null && (reading is null || reading.RequestedAt < rejected.SubmittedAt);
        var checksOk = run is not null && (run.ChecksPassed || run.ChecksAcceptedAt is not null);
        var acceptedBy = run?.ChecksAcceptedBy is { } acceptor ? await db.Users.Where(u => u.Id == acceptor).Select(u => u.FullName).FirstOrDefaultAsync(ct) : null;
        var version = await rules.PaperVersionAsync(book.PaperVersionId!.Value, ct);
        // Older recommendations are not shown while the book is read again.
        var recommendations = run?.Status == EvaluationStatus.Completed && (runIsCurrent || sheet is not null) ? run.Recommendations.ToDictionary(r => r.QuestionId) : [];
        var stage = EvaluationStages.Of(sheet?.Status, returned, reading?.Status, run?.Status, runIsCurrent, checksOk);
        var marks = sheet?.Marks.ToDictionary(m => m.QuestionId) ?? [];
        var submitted = sheet?.Status == MarkSheetStatus.Submitted;
        var parts = version.Parts.OrderBy(p => p.SortOrder).Select(part =>
        {
            var questions = PaperRules.Leaves(version).Where(x => x.PartId == part.Id).ToList();
            return new ReportPartDto(part.Title, PaperRules.DescribeRule(part.AttemptCount, [.. PaperRules.Roots(part)]), part.MaximumMarks,
                submitted ? questions.Select(x => marks[x.Id]).Where(m => m.Counts == true).Sum(m => m.Marks) : null,
                [.. questions.Select(x => new ReportQuestionDto(x.Id, PaperRules.FullNumber(x), x.Text, x.MaximumMarks,
                    recommendations.TryGetValue(x.Id, out var r) ? MarkingRules.ToDto(r) : null, marks.TryGetValue(x.Id, out var m) ? MarkingRules.ToDto(m) : null))]);
        }).ToList();
        // Pass or fail can be told from this paper alone only when it carries all the marks of the subject.
        var subject = book.RegistrationSubject!.ExaminationSubject;
        var whole = subject.MaximumMarks == version.TotalMarks;
        var sees = SeesCandidates;
        return new EvaluationReportDto(book.Id, book.Code, sees ? book.BarcodeSerial : null, sees ? book.RollNumber : null, sees ? book.Candidate!.FullName : null,
            sees ? book.Candidate!.RegistrationNumber : null, sees ? book.Registration!.Technology.Name : null, book.Paper.Examination.Code, book.Paper.Examination.Name, book.Paper.Subject.Code,
            book.Paper.Subject.Name, book.Paper.PaperType, book.Paper.ExamDate, book.PageCount, book.WrittenPages, book.BlankPages, stage,
            stage == EvaluationStage.Failed ? runIsCurrent ? run!.Error : reading!.Error : null, stage == EvaluationStage.MappingReview ? reading!.ToCheck : 0, run?.Engine, run?.CompletedAt, run?.PagesSent ?? [], run?.PagesWithheld ?? [],
            recommendations.Count > 0 ? PaperRules.Total(version, recommendations.ToDictionary(x => x.Key, x => x.Value.RecommendedMarks)).Total : null,
            submitted ? sheet!.TotalMarks : null, version.TotalMarks, whole ? subject.PassingMarks : null, submitted && whole ? sheet!.TotalMarks >= subject.PassingMarks : null,
            sheet?.Reviewer.FullName, sheet?.Decider?.FullName, sheet?.SubmittedAt, sheet?.Comment, runIsCurrent && run!.Status == EvaluationStatus.Completed ? run.CheckProblems : [],
            acceptedBy, run?.ChecksNote, rejected is null ? null : new RejectionDto((rejected.Decider ?? rejected.Reviewer).FullName, rejected.SubmittedAt!.Value, rejected.Comment!),
            parts, recommendations.Count > 0 ? MarkingRules.Unmatched(run) : []);
    }
}
